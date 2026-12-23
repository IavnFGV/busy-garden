using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using BusyGarden.Support;
using BusyGarden.Wpf;

namespace BusyGarden.Gallery;

/// <summary>A program that does not exist. Its «GitHub» answers from memory, nothing goes to the network.</summary>
internal static class Invented
{
    internal static AppInfo App { get; } = new("gallery", "example/gallery", "Gallery",
        Path.Combine(Path.GetTempPath(), "busy-garden-gallery"), new BuildVersion(1, 4, 0, 12), null);

    internal static UpdateChecker Checker(bool newer) => new(App, new Answers(newer));
    internal static Feedback Feedback() => new(App, new Journal(App), new Answers(false));

    private sealed class Answers(bool newer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            var version = newer ? new BuildVersion(1, 5, 0, 13) : App.Version;
            var answer = JsonSerializer.Serialize(new[]
            {
                new
                {
                    draft = false, prerelease = false, tag_name = version.Tag, published_at = "2026-12-18T10:00:00Z",
                    body = Speech.Of("## Новое\n- Окна открываются быстрее и не мелькают в тёмной теме\n- Меню у часов можно пройти стрелками\n- Цвета меняются сразу во всех окнах, перезапускать программу не нужно\n\n## Исправлено\n- Длинные названия больше не обрезаются",
                        "## New\n- Windows open faster and do not flash in the dark theme\n- The menu near the clock can be used with the arrow keys\n- Colors change in all windows at once, no restart is needed\n\n## Fixed\n- Long names are no longer cut"),
                    assets = new[] { new { name = $"Gallery-{version.Tag[1..]}-win-x64-setup.exe", state = "uploaded" } },
                },
            });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer, Encoding.UTF8, "application/json") });
        }
    }
}
