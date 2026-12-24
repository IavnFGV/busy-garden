using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BusyGarden.Support;

namespace BusyGarden.Wpf.Pages;

/// <summary>A message to the developer. What is shown before sending is exactly what is sent.</summary>
public partial class FeedbackPage : UserControl
{
    private Feedback? feedback;
    private byte[]? report; // Built once for the current text, so a repeated attempt is recognised by the server.
    private string? file;
    private readonly List<Screenshot> pictures = [];
    private Screenshot? viewed;

    public event Action? Sent;

    public FeedbackPage() => InitializeComponent();

    /// <param name="journal">What the journal of this program holds and what it never does, in whole sentences.</param>
    public void Connect(Feedback value, string journal)
    {
        feedback = value;
        ContentsText.Text = Speech.Of($"Уйдут это сообщение, приложенные скриншоты, версии программы и Windows и журнал работы. {journal}", $"This message, the attached screenshots, the versions of the program and Windows and the journal will be sent. {journal}");
        MessageBox.MaxLength = Feedback.MaxText;
        Draw();
    }

    /// <param name="message">Goes before what the user has already written.</param>
    public void Problem(string? message = null)
    {
        if (!Form.IsEnabled) return; // Still sending.
        ProblemChoice.IsChecked = true;
        if (message != null && !MessageBox.Text.Contains(message))
            MessageBox.Text = MessageBox.Text.Trim() == "" ? message : $"{message}\n\n{MessageBox.Text}";
        ShowForm();
        ShowMessage();
    }

    /// <summary>Puts the keyboard where the user goes on.</summary>
    public bool FocusCurrent()
    {
        if (Viewer.IsVisible) return ViewerBack.Focus();
        if (Finished.IsVisible) return AgainButton.Focus();
        return PreviewBox.IsVisible ? PreviewBox.Focus() : MessageBox.Focus();
    }

    // Esc closes the large picture first and only then the window.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape && CloseViewer()) e.Handled = true;
    }

    private void Draw()
    {
        if (feedback == null) return; // Still being created from XAML.
        var preview = PreviewBox.Visibility == Visibility.Visible;
        AutomationProperties.SetName(MessageBox, ProblemChoice.IsChecked == true ? Speech.Of("Что случилось", "What happened") : Speech.Of("Что предлагаете", "What you suggest"));
        PreviewButton.Content = preview ? Speech.Of("Вернуться к сообщению", "Back to the message") : Speech.Of("Посмотреть, что уйдёт", "See what will be sent");
        SendButton.Content = !Form.IsEnabled ? Speech.Of("Отправляем…", "Sending…") : feedback.CanSend ? Speech.Of("Отправить", "Send") : Speech.Of("Сохранить в файл", "Save to a file");
        SendButton.ToolTip = feedback.CanSend ? null : Speech.Of("Эта сборка сделана вручную, отправка в ней не подключена", "This build was made by hand, it cannot send");
        SendButton.IsEnabled = Form.IsEnabled && (!string.IsNullOrWhiteSpace(MessageBox.Text) || pictures.Count > 0);
        AttachButton.IsEnabled = pictures.Count < Feedback.MaxPictures;
        Details.Visibility = preview ? Visibility.Collapsed : Visibility.Visible; // The room goes to what is being sent.
    }

    private void Edited(object sender, RoutedEventArgs e)
    {
        (report, file) = (null, null);
        if (feedback == null) return; // Still being created from XAML.
        Tell(null);
        ShowMessage();
    }

    private void ShowMessage()
    {
        PreviewBox.Visibility = Visibility.Collapsed;
        MessageBox.Visibility = Visibility.Visible;
        Draw();
    }

    internal byte[] Report() => report ??= feedback!.Build(ProblemChoice.IsChecked == true, MessageBox.Text, ContactBox.Text,
        [.. pictures.Select(picture => picture.Data)]);

    private void Attach(object sender, RoutedEventArgs e) => Attach(Screenshot.Pick(Window.GetWindow(this)!));

    /// <summary>Pictures from files, as if the user had picked them: a program may offer one it has made itself.</summary>
    public void Attach(IEnumerable<string> paths) => Add([.. paths.Select(path => (Func<Screenshot>)(() => Screenshot.FromFile(path)))]);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        var paste = e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control || e.Key == Key.Insert && Keyboard.Modifiers == ModifierKeys.Shift;
        if (!paste || !Form.IsVisible || !Form.IsEnabled || !Screenshot.InClipboard()) return;
        e.Handled = true;
        try { Add(Screenshot.FromClipboard()); }
        catch (ScreenshotException error) { Tell(error.Message); }
    }

    internal void Add(IReadOnlyList<Func<Screenshot>> added)
    {
        if (added.Count == 0) return;
        var before = pictures.Count;
        string? problem = null;
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            foreach (var read in added)
            {
                if (pictures.Count == Feedback.MaxPictures)
                {
                    problem = Speech.Of("Можно приложить не больше пяти скриншотов, остальные не добавлены.", "No more than five screenshots, the others were not added.");
                    break;
                }
                try { pictures.Add(read()); }
                catch (ScreenshotException error) { problem = error.Message; }
            }
        }
        finally { Mouse.OverrideCursor = null; }
        PicturesChanged(before);
        if (problem != null) Tell(problem);
        else Fits();
    }

    /// <param name="before">The pictures after this one are new and grow into their places.</param>
    private void PicturesChanged(int before = int.MaxValue)
    {
        PictureList.Children.Clear();
        for (var i = 0; i < pictures.Count; i++)
        {
            var picture = pictures[i];
            var open = new Button { Style = (Style)FindResource("Plain"), ToolTip = Speech.Of("Посмотреть крупно", "Look closer") };
            var frame = new Border
            {
                Width = 64, Height = 44, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
                Background = new ImageBrush(picture.Picture) { Stretch = Stretch.UniformToFill },
            };
            RenderOptions.SetBitmapScalingMode(frame, BitmapScalingMode.HighQuality);
            frame.SetResourceReference(Border.BorderBrushProperty, "Line");
            open.Content = frame;
            AutomationProperties.SetName(open, Speech.Of($"Скриншот {i + 1}, посмотреть крупно", $"Screenshot {i + 1}, look closer"));
            open.Click += (_, _) => View(picture);
            var remove = new Button { Style = (Style)FindResource("Quiet"), Content = Speech.Of("Убрать", "Remove"), MinHeight = 28, Padding = new Thickness(0) };
            AutomationProperties.SetName(remove, Speech.Of($"Убрать скриншот {i + 1}", $"Remove screenshot {i + 1}"));
            remove.Click += (_, _) => Remove(picture);
            var place = new StackPanel { Width = 64, Margin = new Thickness(0, 0, 8, 0), Children = { open, remove } };
            PictureList.Children.Add(place);
            if (i >= before) Moves.Added(place);
        }
        PicturesPanel.Visibility = pictures.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Edited(this, new RoutedEventArgs());
    }

    private void Remove(Screenshot picture)
    {
        var at = pictures.IndexOf(picture);
        if (at < 0) return;
        pictures.RemoveAt(at); // It is not sent any more; only its place goes out for a moment.
        var place = (FrameworkElement)PictureList.Children[at];
        if (Animations.Allowed && place.IsVisible) Moves.Removed(place, () => { if (PictureList.Children.Contains(place)) PicturesChanged(); });
        else PicturesChanged();
        Edited(this, new RoutedEventArgs());
        if (pictures.Count > 0) Fits();
        MessageBox.Focus();
    }

    private void View(Screenshot picture)
    {
        viewed = picture;
        ViewerImage.Source = picture.Picture;
        Page.Visibility = Visibility.Collapsed;
        Viewer.Visibility = Visibility.Visible;
        Moves.Page(Viewer);
        ViewerBack.Focus();
    }

    /// <summary>False when no picture is shown large.</summary>
    internal bool CloseViewer()
    {
        if (viewed == null) return false;
        viewed = null;
        ViewerImage.Source = null;
        Viewer.Visibility = Visibility.Collapsed;
        Page.Visibility = Visibility.Visible;
        FocusCurrent();
        return true;
    }

    private void CloseViewer(object sender, RoutedEventArgs e) => CloseViewer();

    private void RemoveViewed(object sender, RoutedEventArgs e)
    {
        var picture = viewed;
        CloseViewer();
        if (picture != null) Remove(picture);
    }

    /// <summary>A file on the disk may be of any size, only sending has a limit.</summary>
    private bool Fits()
    {
        if (!feedback!.CanSend || pictures.Count == 0 || !Feedback.TooLarge(Report())) return true;
        Tell(Speech.Of($"Вместе получилось {Report().Length / 1_000_000.0:0.#} МБ, а отправить можно не больше 20. Уберите один скриншот.", $"Together it is {Report().Length / 1_000_000.0:0.#} MB, and no more than 20 can be sent. Remove one screenshot."));
        return false;
    }

    private void Tell(string? problem)
    {
        Notice.Say(problem ?? "");
        Notice.Visibility = problem != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Fit(object sender, SizeChangedEventArgs e)
    {
        var need = Math.Max(Scroll.ActualHeight, Kinds.ActualHeight + Kinds.Margin.Bottom + Below.ActualHeight + MessageBox.MinHeight);
        Form.Margin = new Thickness(0, 0, need > Scroll.ActualHeight ? 8 : 0, 0); // The bar must not touch the fields.
        Form.Height = need;
    }

    private void TogglePreview(object sender, RoutedEventArgs e)
    {
        var show = PreviewBox.Visibility != Visibility.Visible;
        if (show) PreviewBox.Text = Feedback.Describe(Report());
        PreviewBox.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        MessageBox.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        Draw();
    }

    private async void Send(object sender, RoutedEventArgs e)
    {
        if (!Fits()) return;
        var sending = Report();
        if (!feedback!.CanSend)
        {
            file = null; // Earlier saved messages are the user's now.
            Keep(sending, Speech.Of("Сообщение сохранено. Передайте этот файл разработчику.", "The message is saved. Give this file to the developer."));
            return;
        }
        Form.IsEnabled = false;
        Draw();
        Sending();
        file = Store(sending); // Closing the window while sending must not lose the message.
        try
        {
            await feedback.SendAsync(sending);
            Forget();
            Envelope.Done();
            Finish(Speech.Of("Отправлено. Спасибо!", "Sent. Thank you!"), sent: true);
        }
        catch (SendException error)
        {
            Envelope.Failed();
            Keep(sending, Speech.Of($"{error.Message} Сообщение сохранено в файл, его можно передать разработчику самому.", $"{error.Message} The message is saved to a file, you can give it to the developer yourself."));
        }
        finally
        {
            Form.IsEnabled = true;
            Draw();
        }
    }

    // The answer comes to the same place: the words change and the envelope flies away or shudders.
    private void Sending()
    {
        Envelope.Visibility = Visibility.Visible;
        Envelope.Send();
        FinishedText.Say(Speech.Of("Отправляем…", "Sending…"));
        FinishedText.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
        FinishedButtons.Visibility = Visibility.Hidden;
        Turn(Finished);
    }

    private void Turn(FrameworkElement shown)
    {
        foreach (var part in new FrameworkElement[] { Page, Finished }) part.Visibility = part == shown ? Visibility.Visible : Visibility.Collapsed;
        Moves.Page(shown);
    }

    private void Keep(byte[] sending, string message)
    {
        file ??= Store(sending);
        Finish(file != null ? message : Speech.Of("Не удалось ни отправить, ни сохранить сообщение. Всё осталось в форме.", "The message could be neither sent nor saved. Everything is still in the form."), sent: false);
    }

    private string? Store(byte[] sending)
    {
        Forget(); // The same message from the previous attempt.
        try { return feedback!.Save(sending); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    private void Forget()
    {
        try { if (file != null) File.Delete(file); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { } // An extra copy does no harm.
        file = null;
    }

    private void Finish(string message, bool sent)
    {
        if (sent)
        {
            file = null;
            MessageBox.Clear();
            pictures.Clear();
            PicturesChanged();
        }
        Moves.Words(FinishedText, message);
        FinishedText.SetResourceReference(TextBlock.ForegroundProperty, !sent && file == null ? "Warning" : "Ink");
        AgainButton.Content = sent ? Speech.Of("Написать ещё", "Write another") : Speech.Of("Вернуться к сообщению", "Back to the message");
        FileButton.Visibility = file != null ? Visibility.Visible : Visibility.Collapsed;
        FinishedButtons.Visibility = Visibility.Visible;
        if (Finished.Visibility != Visibility.Visible)
        {
            Envelope.Visibility = Visibility.Collapsed; // Nothing was sent, only saved.
            Turn(Finished);
        }
        if (sent) Sent?.Invoke();
    }

    private void ShowForm()
    {
        CloseViewer();
        if (Page.Visibility == Visibility.Visible) return;
        Envelope.Again();
        Turn(Page);
    }

    private void Again(object sender, RoutedEventArgs e)
    {
        ShowForm();
        MessageBox.Focus();
    }

    private void ShowFile(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file}\""))?.Dispose();
}
