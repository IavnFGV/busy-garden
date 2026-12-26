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

    /// <summary>What is shown while the program is closed for the installation: rule update-install. Without it the flower stands still.</summary>
    public InstallMovie? Installing { get; init; }

    /// <summary>Opens the message to the developer with these words, see FeedbackPage.Problem. The report already has the log of the installer; only the person sends it.</summary>
    public Action<string>? Report { get; init; }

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
    private string? problem, broken; // Broken: an installation has failed, a report can tell why.
    private bool deferred, installing, stopped, checking;
    private bool asked; // Since the window was opened.
    private Window? host;

    private bool? installable; // Said by a preview; otherwise the installer knows.
    private bool previewed;
    private Func<string> label = () => "";
    private readonly FlowerUpdate flower = new(RayMotion.Current);

    public UpdatePage()
    {
        InitializeComponent();
        LiveFlower.Stage = flower;
        Loaded += (_, _) =>
        {
            ShowFlower();
            Draw(); // Only now the buttons have their style and can be measured.
        };
        Texts.Follow(this, Draw);
        IsVisibleChanged += (_, _) => // The settings may have changed meanwhile.
        {
            ShowFlower();
            ShowDaily();
            if (IsVisible && host != null && !asked) Begin(); // The window was hidden and is open again on this page.
        };
    }

    private void ShowFlower()
    {
        var own = ProgressView != null && (Rehearsal != null || Amounts.Visibility == Visibility.Visible);
        Show(LiveFlower, !own);
        Show(ProgressPlace, own);
        LiveFlower.Width = LiveFlower.Height = Lantern.Of(LiveFlower.Flower) != null ? 120 : 96; // The lantern leaves place for its fallen berry.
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

    /// <summary>A drawing of the program itself instead of its flower. It has to be made of the flower too: rule update-flower.</summary>
    public FrameworkElement? ProgressView
    {
        get => ProgressPlace.Content as FrameworkElement;
        set
        {
            ProgressPlace.Content = value;
            ShowFlower();
        }
    }

    public void Connect(UpdateSource value)
    {
        source = value;
        ShowDaily();
        Draw();
        if (value.Checker.State is UpdateState.NotChecked or UpdateState.Checking) return;
        flower.Check(Now);
        Answer();
    }

    /// <summary>The last installation has failed: says so and offers a report. The words are of UpdateInstall.TakeResult.</summary>
    public void Failed(string message)
    {
        problem = broken = message;
        Draw();
    }

    private void Report(object sender, RoutedEventArgs e)
    {
        if (broken != null) source?.Report?.Invoke(broken);
    }

    /// <summary>The page is on the screen: asks by itself, once for every opening of the window, however fresh the daily answer is. A version already found needs no question. Rule update-open.</summary>
    public void Begin()
    {
        if (host == null && (host = Window.GetWindow(this)) != null)
            host.IsVisibleChanged += (_, _) => asked &= host.IsVisible;
        if (source == null || source.Checker.State == UpdateState.Available || asked && source.Checker.State != UpdateState.Failed) return;
        asked = true;
        _ = CheckAsync();
    }

    public async Task CheckAsync()
    {
        if (source == null || transfer != null || installing) return;
        var check = source.Checker.CheckAsync();
        flower.Check(Now);
        Draw();
        await check;
        Answer();
        if (selected != null && source.Checker.Newest?.Version != selected && !deferred)
            (selected, verified, problem) = (null, null, null);
        Draw();
        Checked?.Invoke();
    }

    private void Answer() => flower.Answer(source!.Checker.State switch { UpdateState.Available => true, UpdateState.Failed => null, _ => false }, Now);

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

    private bool CanInstall => installable ?? source is { Download: not null, Install.CanInstall: true };

    private bool HasFile => verified != null || previewed;

    private void Draw()
    {
        if (source == null) return;
        var (updates, version, busy) = (source.Checker, source.App.Version, source.Busy());
        var newest = updates.Newest;
        var available = updates.State == UpdateState.Available;
        var active = transfer != null || installing;
        var chosen = available || selected != null;
        Moves.Words(StateText, installing ? Speech.Text("garden.update.preparing") : HasFile ? Speech.Text("garden.update.ready")
            : checking ? Speech.Text("garden.update.verifying") : transfer != null ? Speech.Text("garden.update.downloading") : updates.State switch
        {
            UpdateState.Available => Speech.Text("garden.update.available"),
            UpdateState.Latest => Speech.Text("garden.update.latest"),
            UpdateState.NoReleases => Speech.Text("garden.update.no-releases"),
            UpdateState.Failed => Speech.Text("garden.update.check-failed"),
            _ => Speech.Text("garden.update.checking"),
        });
        Paint(StateText, updates.State == UpdateState.Failed && !active, "Ink");
        InstalledText.Text = Title(version);
        var next = selected ?? (available ? newest!.Version : null);
        NewText.Text = next != null ? Title(next) : updates.State switch
        {
            UpdateState.Latest => Speech.Text("garden.update.none-newer"),
            UpdateState.NoReleases => Speech.Text("garden.update.none"),
            _ => Speech.Text("garden.update.unknown"),
        };
        Paint(NewText, false, next != null ? "Ink" : "Muted");
        PublishedText.Text = available && newest!.Published is { } date ? Speech.Text("garden.update.published", date.LocalDateTime) : "";
        Show(PublishedText, PublishedText.Text != "");
        NotesText.Text = Plain(newest?.Notes ?? "");
        Show(NotesView, NotesText.Text != "");

        Show(DownloadButton, chosen);
        // A plain button has no fill: its text and not its edge stands in line with the page.
        Actions.Margin = new Thickness(chosen ? 0 : -10, 14, 0, 0);
        DownloadButton.IsEnabled = !active && !(deferred && busy);
        // While its work goes on the button keeps its words, and with them its width.
        if (!active) label = !CanInstall ? () => Speech.Text("garden.update.browser") : busy ? () => source.LaterText
            : HasFile ? () => Speech.Text("garden.update.restart") : selected != null ? () => Speech.Text("garden.update.continue") : () => Speech.Text("garden.update.start");
        if (chosen) Reserve();
        DownloadButton.Content = label();
        Show(ReportButton, broken != null && source.Report != null);
        Show(CancelButton, transfer != null || deferred && HasFile);
        Show(ManualButton, CanInstall && chosen);
        ManualButton.IsEnabled = !installing;
        CheckButton.IsEnabled = !active && updates.State != UpdateState.Checking;

        // Hidden and not collapsed: its line is there from the start.
        Amounts.Visibility = selected != null && progress.Done > 0 || transfer != null ? Visibility.Visible : Visibility.Hidden;
        ShowFlower();
        Amounts.Text = progress.Total is > 0 and var total
            ? Speech.Text("garden.update.amounts", Math.Floor(100.0 * progress.Done / total), Size(progress.Done), Size(total))
            : progress.Done > 0 ? Speech.Text("garden.update.downloaded", Size(progress.Done)) : Speech.Text("garden.update.connecting");
        HowText.Say(problem ?? (deferred ? Speech.Text("garden.update.after-work")
            : installing ? Speech.Text("garden.update.will-reopen")
            : HasFile ? Speech.Text("garden.update.will-update")
            : transfer != null || CanInstall && available ? Speech.Text("garden.update.can-work")
            : Speech.Text("garden.update.network")));
        Paint(HowText, problem != null, "Muted");
    }

    /// <summary>The place for its longest word at once: a button that grows would push the next one under the mouse.</summary>
    private void Reserve()
    {
        DownloadButton.MinWidth = !CanInstall ? 0 : new[] { "garden.update.start", "garden.update.continue", "garden.update.restart" }.Max(word =>
        {
            // A button in the window would measure its new words only in the next layout.
            var like = new Button
            {
                Style = DownloadButton.Style, Padding = DownloadButton.Padding, Content = Speech.Text(word),
                FontFamily = DownloadButton.FontFamily, FontSize = DownloadButton.FontSize, FontWeight = DownloadButton.FontWeight,
            };
            like.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return like.DesiredSize.Width;
        });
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
        if (Rehearsal != null) await RehearseAsync();
        else if (!CanInstall) Manual(sender, e);
        else if (verified != null) await RestartAsync();
        else await DownloadAsync();
    }

    internal async Task DownloadAsync()
    {
        if (source?.Download is not { } download || transfer != null || stopped) return;
        selected ??= source.Checker.Newest!.Version;
        problem = broken = null;
        deferred = source.Busy();
        using var cancel = transfer = new CancellationTokenSource();
        var samples = new Progress<DownloadProgress>(value =>
        {
            if (transfer != cancel || stopped) return;
            (progress, checking) = (value, value.Checking);
            Report(DownloadState.Running);
        });
        flower.Download(Now);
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

    /// <summary>Before the first press, for the gallery and the tests: as in an installed program.</summary>
    internal void Preview()
    {
        installable = true;
        Draw();
    }

    /// <summary>For the gallery: the buttons go through a whole update, but nothing is downloaded and nothing installed. This plays the installation.
    /// The gallery has no flower, so its ProgressView is there all the time.</summary>
    internal Func<Task>? Rehearsal { get; set; }

    private async Task RehearseAsync()
    {
        if (transfer != null || installing) return;
        if (previewed)
        {
            Preview(pressed: true);
            await Rehearsal!();
            (previewed, installing, selected, progress) = (false, false, null, default);
            flower.Restarted(Now);
            flower.Check(Now);
            Answer();
            Draw();
            return;
        }
        const int steps = 60, size = 184_000_000;
        (selected, problem) = (source!.Checker.Newest!.Version, null);
        using var cancel = transfer = new CancellationTokenSource();
        flower.Download(Now);
        try
        {
            for (var step = (int)(progress.Done * steps / size); step <= steps; step++)
            {
                progress = new(size / steps * step, size);
                Report(DownloadState.Running);
                await Task.Delay(100, cancel.Token);
            }
            if (!stopped) Preview(pressed: false);
        }
        catch (OperationCanceledException)
        {
            (transfer, problem) = (null, Speech.Text("garden.update.paused"));
            if (!stopped) Report(DownloadState.Paused);
        }
    }

    /// <summary>A picture of the download, without a download.</summary>
    internal void Preview(DownloadProgress value)
    {
        Preview();
        (selected, transfer, progress) = (source!.Checker.Newest!.Version, new(), value);
        flower.Download(Now);
        Report(DownloadState.Running);
    }

    /// <summary>A picture of the end: the file is here, then the button has been pressed.</summary>
    internal void Preview(bool pressed)
    {
        (transfer, previewed) = (null, true);
        if (!pressed) Report(DownloadState.Done);
        installing = pressed;
        Draw();
    }

    private void Report(DownloadState state)
    {
        Draw();
        switch (state)
        {
            case DownloadState.Running: flower.Share(Share ?? 0, Now); break;
            case DownloadState.Done: flower.Done(Now); break;
            case DownloadState.Paused: flower.Cancelled(Now); break;
            default: flower.Failed(Now); break;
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
        (installing, deferred, problem, broken) = (true, false, null, null);
        Draw();
        var locked = false;
        var opening = WindowAsync(installer); // Both start PowerShell, it takes seconds: side by side.
        try
        {
            using var prepared = await installer.PrepareAsync(verified);
            var window = await opening;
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
                await ShowAsync(window, installer);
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
            problem = broken = error.Message;
            if (error.Kind == "VerifyBeforeLaunch") (verified, progress) = (null, default); // The file has changed: download it anew.
            if (locked) source.Unfreeze();
        }
        finally
        {
            (await opening)?.Dispose();
            installing = false;
            if (!stopped) WorkChanged();
        }
    }

    /// <summary>Null when it cannot be made: the update is more important than its picture.</summary>
    private async Task<InstallWindow?> WindowAsync(UpdateInstall installer)
    {
        try { return await InstallWindow.PrepareAsync(this, source!.Installing, Path.Combine(source.App.DataFolder, "updates", "window"), installer.Receipt, installer.Progress, installer.Exe); }
        catch (Exception error)
        {
            installer.WindowShown(error.GetType().Name);
            return null;
        }
    }

    private static async Task ShowAsync(InstallWindow? window, UpdateInstall installer)
    {
        if (window == null) return;
        try
        {
            await window.ShowAsync();
            installer.WindowShown(null);
        }
        catch (Exception error) { installer.WindowShown(error.GetType().Name); }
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
