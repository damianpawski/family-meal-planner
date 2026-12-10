using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Playwright;

[assembly: AssemblyFixture(typeof(MealPlanner.E2ETests.PublishedApp))]

namespace MealPlanner.E2ETests;

/// <summary>
/// The app as the phone gets it (D7): the AppHost in its <c>published</c> mode starts Postgres,
/// runs <c>mealplanner migrate</c>, publishes the server and runs it in Production. Shared by
/// every test, because starting it takes a minute.
/// </summary>
public sealed class PublishedApp : IAsyncLifetime
{
    private DistributedApplication? _app;
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public Uri BaseAddress { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        // The browser Playwright drives, downloaded on first use. CI installs it, with its
        // system libraries, in a step of its own.
        var exitCode = Microsoft.Playwright.Program.Main(["install", "chromium"]);
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"Installing Playwright's Chromium failed with exit code {exitCode}.");
        }

        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.MealPlanner_AppHost>(
            [
                "AppHost:Published=true",
                // A database of its own, a folder of its own and any free port, and no tunnel.
                "AppHost:Ephemeral=true",
                "AppHost:PublishDirectory=e2e",
                "AppHost:PublishedPort=",
                "AppHost:TunnelId=",
                // So a developer's own tunnel URL, in their environment, stays out of the run.
                "AppHost:TunnelUrl=",
            ]);
        _app = await builder.BuildAsync();
        await _app.StartAsync();

        // The container image, the publish and the migration come first; the first run can
        // be slow.
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("server", timeout.Token);
        BaseAddress = _app.GetEndpoint("server", "http");

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
    }

    /// <summary>A page in a new browser context, so no test sees another's service worker or cache.</summary>
    public async Task<AppPage> OpenAsync(Viewport viewport)
    {
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = BaseAddress.ToString(),
            ViewportSize = viewport.Size,
        });
        return await AppPage.CreateAsync(context);
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }
}
