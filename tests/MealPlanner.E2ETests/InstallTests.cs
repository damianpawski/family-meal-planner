using System.Text.Json;
using Microsoft.Playwright;

namespace MealPlanner.E2ETests;

public sealed class InstallTests(PublishedApp app)
{
    // Chrome's own answer, rather than ours: it checks the manifest, its icons and the service
    // worker the way the install prompt does. The method is experimental.
    [Fact]
    public async Task INST_04_chrome_reports_the_app_installable()
    {
        await using var session = await app.OpenAsync(Viewport.Phone);
        await session.Page.GotoAsync("/");
        await session.Page.Locator("h1").WaitForAsync();
        await session.Page.EvaluateAsync("navigator.serviceWorker.ready");

        var chrome = await session.Context.NewCDPSessionAsync(session.Page);
        var answer = await chrome.SendAsync("Page.getInstallabilityErrors");

        Assert.Empty(answer!.Value.GetProperty("installabilityErrors").EnumerateArray());
    }

    [Fact]
    public async Task INST_04_manifest_opens_full_screen_with_icons_at_192_and_512_and_a_maskable_one()
    {
        await using var session = await app.OpenAsync(Viewport.Phone);

        var manifest = await ManifestAsync(session);

        Assert.Equal("standalone", manifest.GetProperty("display").GetString());
        var icons = manifest.GetProperty("icons").EnumerateArray().Select(icon => (Sizes: icon.GetProperty("sizes").GetString(), Purpose: icon.TryGetProperty("purpose", out var purpose) ? purpose.GetString() : "any")).ToList();
        Assert.Contains(("192x192", "any"), icons);
        Assert.Contains(("512x512", "any"), icons);
        Assert.Contains(("512x512", "maskable"), icons);
    }

    // Android shows the manifest's background colour and the icon while the app starts, and then
    // the loading screen in index.html: if they differed, the screen would flash.
    [Fact]
    public async Task INST_04_splash_background_is_the_loading_screens_background()
    {
        await using var session = await app.OpenAsync(Viewport.Phone);
        var manifest = await ManifestAsync(session);
        var expected = manifest.GetProperty("background_color").GetString()!;

        await session.Page.GotoAsync("/");
        var actual = await session.Page.EvaluateAsync<string>("getComputedStyle(document.body).backgroundColor");

        Assert.Equal(expected, ToHex(actual));
    }

    [Fact]
    public async Task INST_04_start_url_opens_the_week()
    {
        await using var session = await app.OpenAsync(Viewport.Phone);
        var startUrl = (await ManifestAsync(session)).GetProperty("start_url").GetString();

        await session.Page.GotoAsync(startUrl!);

        Assert.Equal("Week", await session.Page.Locator("h1").InnerTextAsync());
        Assert.Equal("/", new Uri(session.Page.Url).AbsolutePath);
    }

    // The first load installs the service worker and fills its cache; the next one is served by
    // it. Offline, only the cache can answer.
    [Fact]
    public async Task INST_04_service_worker_caches_the_app()
    {
        await using var session = await app.OpenAsync(Viewport.Phone);
        await session.Page.GotoAsync("/");
        await session.Page.Locator("h1").WaitForAsync();
        await session.Page.EvaluateAsync("navigator.serviceWorker.ready");
        await session.Page.ReloadAsync();
        await session.Page.Locator("h1").WaitForAsync();

        await session.Context.SetOfflineAsync(true);
        await session.Page.ReloadAsync();

        Assert.Equal("Week", await session.Page.Locator("h1").InnerTextAsync());
        await Assertions.Expect(session.Page.GetByRole(AriaRole.Navigation, new() { Name = "Main" })).ToBeVisibleAsync();
    }

    private static async Task<JsonElement> ManifestAsync(AppPage session)
    {
        var response = await session.Context.APIRequest.GetAsync("manifest.webmanifest");
        return JsonDocument.Parse(await response.BodyAsync()).RootElement.Clone();
    }

    /// <summary>"rgb(255, 255, 255)" as "#ffffff".</summary>
    private static string ToHex(string rgb)
    {
        var channels = rgb.Replace("rgb(", "", StringComparison.Ordinal).Replace(")", "", StringComparison.Ordinal).Split(',', StringSplitOptions.TrimEntries);
        return "#" + string.Concat(channels.Select(channel => int.Parse(channel, System.Globalization.CultureInfo.InvariantCulture).ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
    }
}
