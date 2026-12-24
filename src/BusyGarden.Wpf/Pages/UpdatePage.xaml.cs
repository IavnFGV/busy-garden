using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using BusyGarden.Motion;
using BusyGarden.Support;

namespace BusyGarden.Wpf.Pages;

public enum DownloadState { Running, Paused, Interrupted, Done }

/// <summary>What the page needs from the program. Without Download and Install it only leads to the browser.</summary>
public sealed record UpdateSource(AppInfo App, UpdateChecker Checker)
{
    public UpdateDownload? Download { get; init; }
    public UpdateInstall? Install { get; init; }

    /// <summary>True while the program is doing something that must not be interrupted.</summary>
    public Func<bool> Busy { get; init; } = () => false;

    /// <summary>Stops new work just before the installation; false when some has begun. Unfreeze takes it back.</summary>
    public Func<bool> Freeze { get; init; } = () => true;
    public Action Unfreeze { get; init; } = () => { };

    /// <summary>Saves everything and ends the program. The installer waits for it.</summary>
    public Func<Task> Close { get; init; } = () => { Application.Current.Shutdown(); return Task.CompletedTask; };

    /// <summary>Whether the program looks for updates by itself, see UpdateSchedule. Without it the page has no such choice.</summary>
    public Func<bool>? Daily { get; init; }
    public Action<bool> DailyChosen { get; init; } = _ => { };

    /// <summary>The button while the program is busy.</summary>
    public string LaterText { get; init; } = Speech.Text("garden.update.later");
}

/// <summary>Installed version, the newest one and what changed in it.</summary>
public partial class UpdatePage : UserControl
{
    private UpdateSource? source;
    private CancellationTokenSource? transfer;
    private BuildVersion? selected;
    private VerifiedUpdate? verified;
    private DownloadProgress progress;
    private string? problem;
    private bool deferred, installing, stopped, checking;

    private readonly LanternUpdate lantern = new(RayMotion.Current);

    public UpdatePage()
    {
        InitializeComponent();
        LiveFlower.Stage = lantern;
        Loaded += (_, _) => ShowFlower();
        Texts.Follow(this, Draw);
        IsVisibleChanged += (_, _) => // The settings may have changed meanwhile.
        {
            ShowFlower();
            ShowDaily();
        };
    }

    private void ShowFlower()
    {
        Show(LiveFlower, LiveSign.Of(LiveFlower.Flower) != null);
        LiveFlower.Width = LiveFlower.Height = Lantern.Of(LiveFlower.Flower) != null ? 120 : 72; // The eye tells nothing here: more place for the words.
    }

    private void ShowDaily()
    {
        Show(DailyBox, source?.Daily != null);
        if (source?.Daily is { } daily) DailyBox.IsChecked = daily();
    }

    private void ChooseDaily(object sender, RoutedEventArgs e)
    {
        var on = DailyBox.IsChecked == true;
        if (source?.Daily is { } daily && daily() != on) source.DailyChosen(on);
    }

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>The result of a check: time to put a dot near «Обновление» or take it away.</summary>
    public event Action? Checked;

    /// <summary>The share of the file, null when unknown. For a drawing put into ProgressView.</summary>
    public event Action<double?, DownloadState>? Progressed;

    /// <summary>The update waited for the end of the work and can be installed: the program may ask and call RestartAsync.</summary>
    public event Action? Ready;

    /// <summary>Takes the place of the bar, for example a flower of the program that fills with the download.</summary>
    public FrameworkElement? ProgressView
    {
        get => ProgressPlace.Content as FrameworkElement;
        set => ProgressPlace.Content = value ?? Bar;
    }

    public void Connect(UpdateSource value)
    {
        source = value;
        ShowDaily();
        Draw();
        if (value.Checker.State is UpdateState.NotChecked or UpdateState.Checking) return;
        lantern.Check(Now);
        Answer();
    }

    /// <summary>The page is on the screen: checks once by itself.</summary>
    public void Begin()
    {
        if (source?.Checker.State is UpdateState.NotChecked or UpdateState.Failed) _ = CheckAsync();
    }

    public async Task CheckAsync()
    {
        if (source == null || transfer != null || installing) return;
        var check = source.Checker.CheckAsync();
        lantern.Check(Now);
        Draw();
        await check;
        Answer();
        if (selected != null && source.Checker.Newest?.Version != selected && !deferred)
            (selected, verified, problem) = (null, null, null);
        Draw();
        Checked?.Invoke();
    }

    private void Answer() => lantern.Answer(source!.Checker.State switch { UpdateState.Available => true, UpdateState.Failed => null, _ => false }, Now);

    /// <summary>Call when the program becomes busy or free.</summary>
    public void WorkChanged()
    {
        if (stopped || source == null) return;
        var busy = source.Busy();
        if (busy && (transfer != null || installing)) deferred = true;
        var ready = deferred && !busy && verified != null && transfer == null && !installing;
        if (ready) deferred = false;
        Draw();
        if (ready) Ready?.Invoke();
    }

    /// <summary>The program is closing: the download stops and goes on next time.</summary>
    public void Stop()
    {
        stopped = true;
        transfer?.Cancel();
    }

    public static string Title(BuildVersion version) =>
        version.Released ? Speech.Text("garden.update.build", version.Product, version.Build) : Speech.Text("garden.update.built-by-hand", version.Product);

    private bool CanInstall => source is { Download: not null, Install.CanInstall: true };

    private void Draw()
    {
        if (source == null) return;
        var (updates, version, busy) = (source.Checker, source.App.Version, source.Busy());
        var newest = updates.Newest;
        var available = updates.State == UpdateState.Available;
        var active = transfer != null || installing;
        var chosen = available || selected != null;
        Moves.Words(StateText, installing ? Speech.Text("garden.update.preparing") : verified != null ? Speech.Text("garden.update.ready")
            : checking ? Speech.Text("garden.update.verifying") : transfer != null ? Speech.Text("garden.update.downloading") : updates.State switch
        {
            UpdateState.Available => newest!.Version.Product == version.Product ? Speech.Text("garden.update.new-build", newest.Version.Build) : Speech.Text("garden.update.new-version", Title(newest.Version)),
            UpdateState.Latest => Speech.Text("garden.update.latest"),
            UpdateState.NoReleases => Speech.Text("garden.update.no-releases"),
            UpdateState.Failed => Speech.Text("garden.update.check-failed"),
            _ => Speech.Text("garden.update.checking"),
        });
        Paint(StateText, updates.State == UpdateState.Failed && !active, "Ink");
        InstalledText.Text = Speech.Text("garden.update.installed", Title(version))
            + (available && newest!.Published is { } date ? Speech.Text("garden.update.published", date.LocalDateTime) : "");
        NotesText.Text = Plain(newest?.Notes ?? "");
        Show(NotesView, NotesText.Text != "");

        Show(DownloadButton, !active && chosen);
        // A plain button has no fill: its text and not its edge stands in line with the page.
        Actions.Margin = new Thickness(!active && chosen ? 0 : -10, 14, 0, 0);
        DownloadButton.IsEnabled = !(deferred && busy);
        DownloadButton.Content = !CanInstall ? Speech.Text("garden.update.browser") : busy ? source.LaterText
            : verified != null ? Speech.Text("garden.update.restart") : selected != null ? Speech.Text("garden.update.continue") : Speech.Text("garden.update.start");
        Show(CancelButton, transfer != null || deferred && verified != null);
        Show(ManualButton, CanInstall && chosen);
        CheckButton.IsEnabled = !active && updates.State != UpdateState.Checking;

        Show(ProgressPanel, selected != null && progress.Done > 0 || transfer != null);
        Bar.Value = Share ?? 0;
        Amounts.Text = progress.Total is > 0 and var total
            ? Speech.Text("garden.update.amounts", Math.Floor(100.0 * progress.Done / total), Size(progress.Done), Size(total))
            : progress.Done > 0 ? Speech.Text("garden.update.downloaded", Size(progress.Done)) : Speech.Text("garden.update.connecting");
        HowText.Say(problem ?? (deferred ? Speech.Text("garden.update.after-work")
            : installing ? Speech.Text("garden.update.will-reopen")
            : verified != null ? Speech.Text("garden.update.will-update")
            : transfer != null || CanInstall && available ? Speech.Text("garden.update.can-work")
            : Speech.Text("garden.update.network")));
        Paint(HowText, problem != null, "Muted");
    }

    private double? Share => progress.Total is > 0 and var total ? (double)progress.Done / total : null;

    internal static string Size(long bytes) => bytes < 1_000_000 ? Speech.Text("garden.size.kb", Math.Ceiling(bytes / 1000.0))
        : bytes < 1_000_000_000 ? Speech.Text("garden.size.mb", bytes / 1_000_000.0) : Speech.Text("garden.size.gb", bytes / 1_000_000_000.0);

    /// <summary>Release notes are Markdown; headings and bold marks are only noise here.</summary>
    internal static string Plain(string notes) => string.Join("\n", notes.Replace("\r", "").Replace("**", "").Split('\n')
        .Select(line => line.StartsWith('#') ? line.TrimStart('#', ' ') : line.StartsWith("- ") ? "• " + line[2..] : line));

    private static void Paint(TextBlock block, bool warning, string usual) =>
        block.SetResourceReference(TextBlock.ForegroundProperty, warning ? "Warning" : usual);

    private static void Show(UIElement element, bool visible) => element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    private void Check(object sender, RoutedEventArgs e) => _ = CheckAsync();

    private async void Update(object sender, RoutedEventArgs e)
    {
        if (!CanInstall) Manual(sender, e);
        else if (verified != null) await RestartAsync();
        else await DownloadAsync();
    }

    internal async Task DownloadAsync()
    {
        if (source?.Download is not { } download || transfer != null || stopped) return;
        selected ??= source.Checker.Newest!.Version;
        problem = null;
        deferred = source.Busy();
        using var cancel = transfer = new CancellationTokenSource();
        var samples = new Progress<DownloadProgress>(value =>
        {
            if (transfer != cancel || stopped) return;
            (progress, checking) = (value, value.Checking);
            Report(DownloadState.Running);
        });
        lantern.Download(Now);
        Report(DownloadState.Running);
        var state = DownloadState.Done;
        try
        {
            verified = await download.DownloadAsync(selected, samples, cancel.Token);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            state = DownloadState.Paused;
            problem = Speech.Text("garden.update.paused");
        }
        catch (UpdateException error)
        {
            state = DownloadState.Interrupted;
            problem = error.Message;
            if (error.Kind is "ChecksumMismatch" or "Checksums" or "Size") progress = default; // It begins anew.
        }
        finally
        {
            (transfer, checking) = (null, false);
        }
        if (stopped) return;
        Report(state);
        WorkChanged();
    }

    /// <summary>A picture of the download for the gallery, without a download.</summary>
    internal void Preview(DownloadProgress value)
    {
        (selected, transfer, progress) = (source!.Checker.Newest!.Version, new(), value);
        lantern.Download(Now);
        Report(DownloadState.Running);
    }

    private void Report(DownloadState state)
    {
        Draw();
        switch (state)
        {
            case DownloadState.Running: lantern.Share(Share ?? 0, Now); break;
            case DownloadState.Done: lantern.Done(Now); break;
            case DownloadState.Paused: lantern.Cancelled(Now); break;
            default: lantern.Failed(Now); break;
        }
        Progressed?.Invoke(Share, state);
    }

    /// <summary>Installs the update that has been downloaded: the program closes and opens again.</summary>
    public async Task RestartAsync()
    {
        if (source is not { Install: { } installer } || installing || stopped || verified == null) return;
        if (source.Busy())
        {
            deferred = true;
            Draw();
            return;
        }
        (installing, deferred, problem) = (true, false, null);
        Draw();
        var locked = false;
        try
        {
            using var prepared = await installer.PrepareAsync(verified);
            try
            {
                if (stopped) return;
                if (deferred || !(locked = source.Freeze()))
                {
                    deferred = true;
                    return;
                }
                await installer.ArmAsync(prepared);
                if (stopped || deferred || source.Busy())
                {
                    deferred = !stopped;
                    source.Unfreeze();
                    return;
                }
                installer.Commit(prepared);
                await source.Close();
            }
            finally
            {
                try { prepared.StandardInput.Close(); }
                catch (IOException) { }
            }
        }
        catch (UpdateException error)
        {
            problem = error.Message;
            if (error.Kind == "VerifyBeforeLaunch") (verified, progress) = (null, default); // The file has changed: download it anew.
            if (locked) source.Unfreeze();
        }
        finally
        {
            installing = false;
            if (!stopped) WorkChanged();
        }
    }

    private void Cancel(object sender, RoutedEventArgs e)
    {
        transfer?.Cancel();
        deferred = false;
        Draw();
    }

    private void Manual(object sender, RoutedEventArgs e) =>
        Open(selected is { } version ? UpdateChecker.DownloadAddress(source!.App, version) : source!.Checker.Newest!.Download);

    private void OpenRelease(object sender, RoutedEventArgs e) =>
        Open(source?.Checker.Newest?.Page ?? new Uri($"https://github.com/{source!.App.Repo}/releases"));

    internal static void Open(Uri address) => Process.Start(new ProcessStartInfo(address.ToString()) { UseShellExecute = true })?.Dispose();
}
