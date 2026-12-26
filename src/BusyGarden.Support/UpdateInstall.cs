using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace BusyGarden.Support;

[SupportedOSPlatform("windows")]
public sealed class UpdateInstall(AppInfo app, Journal journal, bool demo)
{
    private readonly string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(app.InstallRoot ?? throw new ArgumentException("InstallRoot is required", nameof(app))));
    /// <summary>The program itself, for the one who waits until it opens again.</summary>
    public string Exe => Path.Combine(root, "app", app.ExeName);
    /// <summary>Lies there from ArmAsync until the program has opened again and called TakeResult: a tag, a state and the process that installs.</summary>
    public string Receipt
    {
        get
        {
            var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(root.ToUpperInvariant())));
            return Path.Combine(app.DataFolder, "updates", $"result-{id}.txt");
        }
    }

    /// <summary>How much is installed, from 1 to 100, written by the installer: installer/progress.iss.</summary>
    public string Progress => Path.ChangeExtension(Receipt, ".progress");

    /// <summary>What the installer itself has written about its work. Its end goes into the journal when something was wrong.</summary>
    public string SetupLog => Path.ChangeExtension(Receipt, ".log");

    public bool CanInstall
    {
        get
        {
            if (!app.Version.Released || string.IsNullOrWhiteSpace(app.InstallId) || !string.Equals(Environment.ProcessPath, Exe, StringComparison.OrdinalIgnoreCase))
                return false;
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{app.InstallId}_is1");
                return key?.GetValue("InstallLocation") is string location &&
                    string.Equals(Path.TrimEndingDirectorySeparator(location), root, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                return false;
            }
        }
    }

    public async Task<Process> PrepareAsync(VerifiedUpdate update)
    {
        try
        {
            if (!CanInstall) throw Failure("NotInstalled");
            CheckOtherCopies();
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
                WorkingDirectory = Path.GetDirectoryName(update.File)!,
            };
            foreach (var arg in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                         "-File", Path.Combine(root, "installer", "update.ps1") })
                start.ArgumentList.Add(arg);
            foreach (var (name, value) in new[]
                     {
                         ("FILE", update.File), ("HASH", update.Sha256), ("ROOT", root), ("PARENT", Environment.ProcessId.ToString(CultureInfo.InvariantCulture)),
                         ("PARENT_EXE", Exe), ("RECEIPT", Receipt), ("TAG", update.Version.Tag), ("DEMO", demo ? "1" : "0"),
                         ("EXTRA", $"/PROGRESS=\"{Progress}\" /LOG=\"{SetupLog}\""),
                     })
                foreach (var prefix in new[] { "APP_UPDATE_", app.UpdateEnvironmentPrefix }) start.Environment[prefix + name] = value;
            Forget();
            var process = Process.Start(start) ?? throw Failure("Worker");
            try
            {
                var reply = await Reply(process);
                if (reply != "READY") throw Failure(reply);
                Log("update_verify", null);
                return process;
            }
            catch
            {
                try { process.StandardInput.Close(); }
                catch (IOException) { }
                process.Dispose();
                throw;
            }
        }
        catch (Exception error) when (error is IOException or Win32Exception or UnauthorizedAccessException or TimeoutException)
        {
            var failure = error as UpdateException ?? Failure("Worker");
            Log(failure.Kind == "VerifyBeforeLaunch" ? "update_verify" : "update_install", failure.Kind);
            throw failure;
        }
    }

    public async Task ArmAsync(Process prepared)
    {
        try
        {
            await prepared.StandardInput.WriteLineAsync("GO");
            await prepared.StandardInput.FlushAsync();
            var reply = await Reply(prepared);
            if (reply != "GO") throw Failure(reply);
        }
        catch (Exception error) when (error is IOException or TimeoutException)
        {
            var failure = error as UpdateException ?? Failure("Worker");
            Log("update_install", failure.Kind);
            throw failure;
        }
    }

    public void Commit(Process prepared)
    {
        try
        {
            CheckOtherCopies();
            prepared.StandardInput.WriteLine("EXIT");
            prepared.StandardInput.Flush();
        }
        catch (Exception error) when (error is IOException or Win32Exception)
        {
            var failure = error as UpdateException ?? Failure("Worker");
            Log("update_install", failure.Kind);
            throw failure;
        }
    }

    private void CheckOtherCopies()
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe));
        try
        {
            foreach (var process in processes)
            {
                if (process.Id == Environment.ProcessId) continue;
                string? path;
                try { path = process.MainModule?.FileName; }
                catch (Exception error) when (error is Win32Exception or InvalidOperationException) { continue; }
                if (string.Equals(path, Exe, StringComparison.OrdinalIgnoreCase)) throw Failure("OtherCopy");
            }
        }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    public (BuildVersion Version, string? Error)? TakeResult(bool relaunched)
    {
        try
        {
            var receipt = Receipt;
            if (!File.Exists(receipt)) return null;
            var fields = File.ReadAllLines(receipt);
            if (fields is not [var tag, var state, var pid] || BuildVersion.Parse(tag) is not { } target) return null;
            if (state == "Pending" && !relaunched && int.TryParse(pid, out var worker) && WorkerRunning(worker)) return null;
            var result = state == "Pending" && target == app.Version ? null : Failure(state);
            var claimed = receipt + "." + Environment.ProcessId;
            File.Move(receipt, claimed, overwrite: true);
            File.Delete(claimed);
            var work = SetupStory.Read(SetupLog, root);
            var trouble = result?.Kind ?? (work?.Broken == true ? "AfterInstall" : null); // Setup may say that all is well and still have stumbled.
            Log("update_install", trouble, state.Split(':') is [_, var code] ? $"Setup exit code {code}" : null, trouble == null ? null : work?.Text);
            Forget();
            return (target, result?.Message);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    // The installer that has opened this program still writes its log: it is deleted before the next update.
    private void Forget()
    {
        foreach (var old in new[] { Progress, SetupLog })
            try { File.Delete(old); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    private static bool WorkerRunning(int id)
    {
        try { using var worker = Process.GetProcessById(id); return worker.ProcessName == "powershell" && !worker.HasExited; }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception) { return false; }
    }

    private static async Task<string?> Reply(Process process) =>
        await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(60));

    /// <summary>Whether the window of the installation was shown. The update does not depend on it.</summary>
    public void WindowShown(string? error) => Log("update_window", error);

    private void Log(string operation, string? error, string? message = null, string? story = null) => journal.Add(new JournalEvent(Guid.NewGuid().ToString(),
        error == null ? "succeeded" : "failed", operation, error == null ? null : new EventError(error, message, story)));

    private UpdateException Failure(string? kind) => kind?.Split(':')[0] switch
    {
        "OtherCopy" => new("OtherCopy", app.OtherCopyMessage ?? Tongue.Text("garden.install.another-copy")),
        "VerifyBeforeLaunch" => new("VerifyBeforeLaunch", Tongue.Text("garden.install.changed")),
        "Launch" => new("Launch", Tongue.Text("garden.install.not-started")),
        "NotInstalled" => new("NotInstalled", Tongue.Text("garden.install.by-hand")),
        "WindowExit" => new("WindowExit", app.WindowExitMessage ?? Tongue.Text("garden.install.not-closed")),
        "Install" => new("Install", Tongue.Text("garden.install.not-finished")),
        _ => new("Worker", Tongue.Text("garden.install.failed")),
    };
}
