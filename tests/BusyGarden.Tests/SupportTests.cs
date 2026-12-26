using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using BusyGarden.Support;
using Xunit;

namespace BusyGarden.Tests;

public sealed class SupportTests : IDisposable
{
    private const string Key = "secret-upload-key";
    private readonly string folder = Directory.CreateTempSubdirectory("app-support-").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    private sealed class Fake(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            if (request.Content != null) await request.Content.LoadIntoBufferAsync();
            return answer(request);
        }
    }

    private AppInfo App(int build = 5) => new("sample", "owner/sample", "Sample", folder, new BuildVersion(0, 2, 0, build), null);

    private string Settings(string url = "https://hub.example/v1/reports")
    {
        var path = Path.Combine(folder, "report-hub.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new { url, token = Key }));
        return path;
    }

    private static string Release(string tag, bool draft = false, string? asset = null) => JsonSerializer.Serialize(new
    {
        draft, prerelease = false, tag_name = tag, body = "Что нового", published_at = "2026-12-15T10:00:00Z",
        html_url = "https://evil.example/", assets = new[] { new { name = asset ?? $"Sample-{tag[1..]}-win-x64-setup.exe", state = "uploaded" } },
    });

    private async Task<UpdateChecker> Check(HttpStatusCode code, string body, int build = 5)
    {
        var checker = new UpdateChecker(App(build), new Fake(_ => new(code) { Content = new StringContent(body) }));
        await checker.CheckAsync();
        return checker;
    }

    [Fact]
    public async Task SecondQuestionWaitsForTheSameAnswer()
    {
        var slow = new Slow();
        var checker = new UpdateChecker(App(), slow);
        var (first, second) = (checker.CheckAsync(), checker.CheckAsync());
        Assert.False(second.IsCompleted);
        slow.Answer.SetResult(new(HttpStatusCode.OK) { Content = new StringContent("[]") });
        await second;
        Assert.Equal((1, UpdateState.NoReleases), (slow.Asked, checker.State));
        await first;
    }

    private sealed class Slow : HttpMessageHandler
    {
        internal readonly TaskCompletionSource<HttpResponseMessage> Answer = new();
        internal int Asked;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            Asked++;
            return Answer.Task;
        }
    }

    private async Task<(UpdateChecker Checker, List<string> Asked)> CheckMoved(Func<Uri, string?> moved)
    {
        var asked = new List<string>();
        var checker = new UpdateChecker(App(), new Fake(request =>
        {
            asked.Add(request.RequestUri!.AbsoluteUri);
            Assert.Equal(["Accept", "User-Agent"], request.Headers.Select(header => header.Key).Order());
            return moved(request.RequestUri) is { } next
                ? new(HttpStatusCode.MovedPermanently) { Headers = { Location = new Uri(next) } }
                : new(HttpStatusCode.OK) { Content = new StringContent($"[{Release("v0.3.0-build.0006")}]") };
        }));
        await checker.CheckAsync();
        return (checker, asked);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://api.github.com/repositories/1/releases?per_page=100")]
    [InlineData("https://github.com/repositories/1/releases?per_page=100")]
    public async Task CheckFollowsARenamedRepository(string? address)
    {
        const string first = "https://api.github.com/repos/owner/sample/releases?per_page=100";
        var (checker, asked) = await CheckMoved(url => url.AbsoluteUri == first ? address : null);
        Assert.Equal(UpdateState.Available, checker.State);
        Assert.Equal(address == null ? [first] : [first, address], asked);
        Assert.Equal("https://github.com/owner/sample/releases/tag/v0.3.0-build.0006", checker.Newest!.Page.AbsoluteUri);
    }

    [Theory]
    [InlineData("https://elsewhere.test/releases")]
    [InlineData("http://api.github.com/repositories/1/releases")]
    [InlineData("https://api.github.com.evil.example/repositories/1/releases")]
    [InlineData("https://evil-api.github.com/repositories/1/releases")]
    [InlineData("https://api.github.com:8443/repositories/1/releases")]
    [InlineData("https://user@api.github.com/repositories/1/releases")]
    public async Task CheckRefusesUnexpectedRedirects(string address)
    {
        var (checker, asked) = await CheckMoved(_ => address);
        Assert.Equal((UpdateState.Failed, 1), (checker.State, asked.Count));
        Assert.Null(checker.Newest);
    }

    [Fact]
    public async Task CheckRefusesACircleOfRedirects()
    {
        var (checker, asked) = await CheckMoved(url => url.AbsoluteUri);
        Assert.Equal((UpdateState.Failed, 4), (checker.State, asked.Count));
    }

    [Fact]
    public async Task ScheduleLooksOnceADayAndIsQuietAboutFailures()
    {
        var asked = 0;
        var code = HttpStatusCode.BadGateway;
        var body = $"[{Release("v0.0.1-build.0001")}]";
        var allowed = true;
        var checker = new UpdateChecker(App(5), new Fake(_ => { asked++; return new(code) { Content = new StringContent(body) }; }));
        using var schedule = new UpdateSchedule(checker, () => allowed);
        var told = 0;
        schedule.Checked += () => told++;
        var now = new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

        await schedule.TickAsync(now); // No network: nothing is said, the next hour asks again.
        Assert.Equal((1, 0), (asked, told));
        code = HttpStatusCode.OK;
        await schedule.TickAsync(now.AddHours(1));
        Assert.Equal((2, 1), (asked, told));
        await schedule.TickAsync(now.AddHours(20));
        Assert.Equal(2, asked);

        allowed = false;
        await schedule.TickAsync(now.AddDays(2));
        Assert.Equal(2, asked);
        allowed = true;
        body = $"[{Release("v9.0.0-build.0009")}]";
        await schedule.TickAsync(now.AddDays(2));
        Assert.Equal((3, 2, UpdateState.Available), (asked, told, checker.State));

        code = HttpStatusCode.BadGateway; // The version found stays found.
        await schedule.TickAsync(now.AddDays(4));
        Assert.Equal((3, UpdateState.Available), (asked, checker.State));
    }

    [Fact]
    public async Task NewestReleaseIsChosenByNumberAndLinksAreOurOwn()
    {
        var body = $"[{Release("v0.2.0-build.0009")},{Release("v0.2.0-build.0010")},{Release("v9.0.0-build.0001", draft: true)}," +
                   $"{Release("v8.0.0-build.0001", asset: "other.zip")},{Release("nightly")}]";
        var checker = await Check(HttpStatusCode.OK, body);
        Assert.Equal(UpdateState.Available, checker.State);
        Assert.Equal("v0.2.0-build.0010", checker.Newest!.Version.Tag);
        Assert.Equal("https://github.com/owner/sample/releases/download/v0.2.0-build.0010/Sample-0.2.0-build.0010-win-x64-setup.exe",
            checker.Newest.Download.ToString());
        Assert.Equal(UpdateState.Latest, (await Check(HttpStatusCode.OK, body, build: 10)).State);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "{}", UpdateState.NoReleases)]
    [InlineData(HttpStatusCode.OK, "[]", UpdateState.NoReleases)]
    [InlineData(HttpStatusCode.Forbidden, "{}", UpdateState.Failed)]
    [InlineData(HttpStatusCode.OK, "<html>", UpdateState.Failed)]
    [InlineData(HttpStatusCode.OK, "{}", UpdateState.Failed)]
    [InlineData(HttpStatusCode.OK, "[{}]", UpdateState.NoReleases)]
    public async Task BadAnswersBecomeStates(HttpStatusCode code, string body, UpdateState expected) =>
        Assert.Equal(expected, (await Check(code, body)).State);

    [Fact]
    public async Task ReportHoldsOnlyWhatWasPromisedAndTheKeyStaysInTheHeader()
    {
        var journal = new Journal(App());
        journal.Add(new JournalEvent("a", "failed", "speech", new EventError("ValueError", "плохо", "Traceback")));
        HttpRequestMessage? sent = null;
        byte[]? body = null;
        var feedback = new Feedback(App() with { ReportSettings = Settings() }, journal, new Fake(request =>
        {
            (sent, body) = (request, request.Content!.ReadAsByteArrayAsync().Result);
            return new(HttpStatusCode.Created);
        })) { Failures = _ => [] };
        var report = feedback.Build(true, "  Не работает  ", " ");
        await feedback.SendAsync(report);
        Assert.Equal($"Bearer {Key}", sent!.Headers.Authorization!.ToString());
        Assert.NotNull(sent.Content!.Headers.ContentLength);
        Assert.True(body.AsSpan().IndexOf(report) > 0);
        using var zip = new ZipArchive(new MemoryStream(report));
        Assert.Equal(["report-hub/envelope.json", "report-hub/events.jsonl"], zip.Entries.Select(entry => entry.FullName));
        var texts = zip.Entries.Select(entry => new StreamReader(entry.Open(), Encoding.UTF8).ReadToEnd()).ToList();
        Assert.DoesNotContain(texts, text => text.Contains(Key));
        var envelope = JsonDocument.Parse(texts[0]).RootElement;
        Assert.Equal("Не работает", envelope.GetProperty("description").GetString());
        Assert.Equal("v0.2.0-build.0005", envelope.GetProperty("source").GetProperty("ref").GetString());
        Assert.False(envelope.TryGetProperty("contact", out _));
        Assert.Equal("ValueError", JsonDocument.Parse(texts[1]).RootElement.GetProperty("error").GetProperty("type").GetString());
        var again = JsonDocument.Parse(new StreamReader(new ZipArchive(new MemoryStream(feedback.Build(false, "x", null)))
            .Entries[0].Open()).ReadToEnd()).RootElement;
        Assert.Equal(envelope.GetProperty("installation_id").GetString(), again.GetProperty("installation_id").GetString());
    }

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1], Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 2],
        WebP = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, 3];

    [Fact]
    public void PicturesKeepTheirOrderAndNeedNoText()
    {
        var report = new Feedback(App() with { ReportSettings = Settings() }, new Journal(App())).Build(true, "", null, [Jpeg, Png, WebP]);
        using var zip = new ZipArchive(new MemoryStream(report));
        Assert.Equal(["report-hub/screenshots/01.jpg", "report-hub/screenshots/02.png", "report-hub/screenshots/03.webp"],
            zip.Entries.Skip(2).Select(entry => entry.FullName));
        using var stored = new MemoryStream();
        using (var second = zip.Entries[3].Open()) second.CopyTo(stored);
        Assert.Equal(Png, stored.ToArray());
        Assert.Equal("", JsonDocument.Parse(new StreamReader(zip.Entries[0].Open()).ReadToEnd()).RootElement.GetProperty("description").GetString());
        Assert.Contains("report-hub/screenshots/02.png\n(картинка, 1 КБ)", Feedback.Describe(report));
    }

    [Fact]
    public void PicturesTheHubWouldSkipAreRefused()
    {
        var feedback = new Feedback(App() with { ReportSettings = Settings() }, new Journal(App()));
        Assert.Throws<ArgumentException>(() => feedback.Build(true, "x", null, [.. Enumerable.Repeat(Png, Feedback.MaxPictures + 1)]));
        Assert.Throws<ArgumentException>(() => feedback.Build(true, "x", null, [[.. Png, .. new byte[Feedback.MaxPicture]]]));
        Assert.Throws<ArgumentException>(() => feedback.Build(true, "x", null, ["GIF89a"u8.ToArray()]));
        byte[] large = [.. Png, .. new byte[Feedback.MaxPicture - Png.Length]];
        Assert.True(Feedback.Fits(feedback.Build(true, "x", null, [large, large, large])));
        Assert.True(Feedback.TooLarge(feedback.Build(true, "x", null, [large, large, large, large])));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, null)]
    [InlineData(HttpStatusCode.Unauthorized, "ключ")]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, "большой")]
    [InlineData(HttpStatusCode.TooManyRequests, "позже")]
    [InlineData(HttpStatusCode.BadGateway, "502")]
    [InlineData(HttpStatusCode.Found, "302")]
    public async Task AnswersOfTheHubAreExplained(HttpStatusCode code, string? expected)
    {
        var feedback = new Feedback(App() with { ReportSettings = Settings() }, new Journal(App()), new Fake(_ => new(code)));
        var error = await Record.ExceptionAsync(() => feedback.SendAsync([1]));
        if (expected == null) Assert.Null(error);
        else Assert.Contains(expected, Assert.IsType<SendException>(error).Message);
    }

    [Fact]
    public void WithoutASafeAddressTheReportCanOnlyBeSaved()
    {
        Assert.False(new Feedback(App(), new Journal(App())).CanSend);
        Assert.False(new Feedback(App() with { ReportSettings = Settings("http://hub.example/v1/reports") }, new Journal(App())).CanSend);
        Assert.True(new Feedback(App() with { ReportSettings = Settings() }, new Journal(App())).CanSend);
        Assert.True(new Feedback(App() with { ReportSettings = Settings("http://127.0.0.1:8000/v1/reports") }, new Journal(App())).CanSend);
        File.WriteAllText(Path.Combine(folder, "report-hub.json"), "{\"url\": null}");
        Assert.False(new Feedback(App() with { ReportSettings = Path.Combine(folder, "report-hub.json") }, new Journal(App())).CanSend);
    }

    [Fact]
    public void JournalIsShortAndHandBuildsHaveNoNumber()
    {
        var journal = new Journal(App(build: 0));
        for (var i = 0; i < 510; i++) journal.Add(new JournalEvent($"{i}", "succeeded", "call"));
        var lines = journal.Read().Trim().Split('\n');
        Assert.Equal(500, lines.Length);
        Assert.DoesNotContain("\"build\"", lines[^1]);
        Assert.Equal("509", JsonDocument.Parse(lines[^1]).RootElement.GetProperty("id").GetString());
    }

    [Fact]
    public async Task OneStrangeReleaseAndATornJournalLineDoNoHarm()
    {
        string Entry(string tag) => $$"""{"draft":false,"prerelease":false,"tag_name":"{{tag}}","body":null,"published_at":null,"assets":[{"name":"Sample-{{tag[1..]}}-win-x64-setup.exe","state":"uploaded"}]}""";
        var checker = await Check(HttpStatusCode.OK, $"[{{}},{Entry("v0.3.0-build.00009")},{Entry("v0.2.0-build.0002")}]");
        Assert.Equal("v0.2.0-build.0002", checker.Newest!.Version.Tag);
        Assert.Null(checker.Newest.Published);
        File.WriteAllText(Path.Combine(folder, "events.jsonl"), "{\"id\":\"a\"}\n{\"id\":\"to");
        Assert.Equal("{\"id\":\"a\"}\n", new Journal(App()).Read());
    }

    [Fact]
    public async Task DifferentApplicationsHaveTheirOwnPathsAddressesAndMessages()
    {
        var first = App() with
        {
            Id = "alfa", Asset = "Alfa", Repo = "owner/alfa",
            DataFolder = Path.Combine(folder, "alfa-data"),
            InstallRoot = Path.Combine(folder, "alfa-install"), ExeName = "AlfaLauncher.exe",
            ReportSettings = Settings(), ReportAddress = new Uri("https://alfa.example/reports"),
            WindowExitMessage = "Альфа ещё работает."
        };
        var second = first with
        {
            Id = "beta", Asset = "Beta", Repo = "owner/beta",
            DataFolder = Path.Combine(folder, "beta-data"),
            InstallRoot = Path.Combine(folder, "beta-install"), ExeName = "BetaLauncher.exe",
            ReportAddress = new Uri("https://beta.example/reports"),
            WindowExitMessage = "Бета ещё работает."
        };
        foreach (var app in new[] { first, second })
        {
            var journal = new Journal(app);
            journal.Add(new JournalEvent(app.Id, "succeeded", "sample"));
            Assert.Contains(app.Id, journal.Read());
            var feedback = new Feedback(app, journal, new Fake(request =>
            {
                Assert.Equal(app.ReportAddress, request.RequestUri);
                return new(HttpStatusCode.Created);
            }));
            var report = feedback.Build(false, app.Id, null);
            var saved = feedback.Save(report);
            Assert.Equal(Path.Combine(app.DataFolder, "reports"), Path.GetDirectoryName(saved));
            Assert.StartsWith(app.Asset + "-report-", Path.GetFileName(saved));
            Assert.Contains($"\"app\": \"{app.Id}\"", Feedback.Describe(report));
            await feedback.SendAsync(report);
            var checker = new UpdateChecker(app);
            checker.UseDemoRelease();
            Assert.Contains(app.Repo, checker.Newest!.Download.AbsoluteUri);
            Assert.Contains(app.Asset + "-", checker.Newest.Download.AbsoluteUri);

            if (OperatingSystem.IsWindows())
            {
                var root = Path.GetFullPath(app.InstallRoot!);
                var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                    Encoding.UTF8.GetBytes(root.ToUpperInvariant())));
                var updates = Path.Combine(app.DataFolder, "updates");
                Directory.CreateDirectory(updates);
                var receipt = Path.Combine(updates, $"result-{hash}.txt");
                File.WriteAllLines(receipt, [app.Version.Tag, "WindowExit", "0"]);
                var result = new UpdateInstall(app, journal, demo: false).TakeResult(relaunched: false);
                Assert.Equal(app.WindowExitMessage, result!.Value.Error);
                Assert.False(File.Exists(receipt));
            }
        }
        Assert.DoesNotContain(second.Id, new Journal(first).Read());
        Assert.DoesNotContain(first.Id, new Journal(second).Read());
        Assert.NotEqual(File.ReadAllText(Path.Combine(first.DataFolder, "installation-id")),
            File.ReadAllText(Path.Combine(second.DataFolder, "installation-id")));
    }

    [Fact]
    public void FailedInstallationTellsWhyAndNotWho()
    {
        if (!OperatingSystem.IsWindows()) return;
        var app = App() with { InstallRoot = Path.Combine(folder, "My Games"), ReportSettings = Settings() };
        var (journal, install) = (new Journal(app), new UpdateInstall(app, new Journal(app), demo: false));
        Directory.CreateDirectory(Path.GetDirectoryName(install.Receipt)!);
        File.WriteAllLines(install.SetupLog, ["1   Setup command line: /DIR=\"" + app.InstallRoot + "\"", "2   Original: C:\\Users\\Кто Нибудь\\a.exe",
            "3   -- File entry --", "4   Dest filename: C:\\secret.txt", $"5   User name: {Environment.UserName}", "6   Exception message:", "    No space"]);
        File.WriteAllLines(install.Receipt, [app.Version.Tag, "Install:5", "0"]);
        Assert.NotNull(install.TakeResult(relaunched: false)!.Value.Error);
        var report = Feedback.Describe(new Feedback(app, journal).Build(true, "", null));
        foreach (var kept in new[] { "Setup exit code 5", "No space", "{app}", "{user}" }) Assert.Contains(kept, report);
        foreach (var gone in new[] { "My Games", "Кто Нибудь", "secret.txt", $"User name: {Environment.UserName}" }) Assert.DoesNotContain(gone, report);
        Assert.False(File.Exists(install.SetupLog));

        // It is open, but the installer has stumbled: the person is not told, the journal is.
        File.WriteAllLines(install.SetupLog, ["1   Runtime error (at 7:201)"]);
        File.WriteAllLines(install.Receipt, [app.Version.Tag, "Pending", "0"]);
        using (File.Open(install.SetupLog, FileMode.Open, FileAccess.Write, FileShare.Read)) // Setup is still writing.
            Assert.Null(install.TakeResult(relaunched: true)!.Value.Error);
        Assert.Contains("AfterInstall", journal.Read());
    }

    [Fact]
    public void LibrarySourcesDoNotContainApplicationNames()
    {
        DirectoryInfo? root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "BusyGarden.sln")))
            root = root.Parent;
        Assert.NotNull(root);
        var library = Path.Combine(root.FullName, "src", "BusyGarden.Support");
        var files = Directory.GetFiles(library, "*.cs");
        Assert.Equal(9, files.Length);
        foreach (var file in files)
        {
            var source = File.ReadAllText(file);
            foreach (var name in new[] { "HandySteno", "Стенограф", "LimitsMeter", "Limits Meter" })
                Assert.DoesNotContain(name, source, StringComparison.OrdinalIgnoreCase);
        }
    }
}