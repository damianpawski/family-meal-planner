using System.Collections.Concurrent;
using Microsoft.Playwright;

namespace MealPlanner.E2ETests;

/// <summary>
/// A page of the app that fails the test if the browser blocks anything the policy forbids
/// (ADR 14), so an inline style added in a later milestone, from our code or a library, is
/// caught without a test of its own.
/// </summary>
public sealed class AppPage : IAsyncDisposable
{
    private readonly ConcurrentQueue<string> _violations = new();

    private AppPage(IBrowserContext context, IPage page)
    {
        Context = context;
        Page = page;
    }

    public IBrowserContext Context { get; }

    public IPage Page { get; }

    internal static async Task<AppPage> CreateAsync(IBrowserContext context)
    {
        var page = await context.NewPageAsync();
        var appPage = new AppPage(context, page);
        await page.ExposeFunctionAsync<string, string?>("reportCspViolation", violation =>
        {
            appPage._violations.Enqueue(violation);
            return null;
        });
        await page.AddInitScriptAsync("""
            document.addEventListener('securitypolicyviolation', event =>
                window.reportCspViolation(`${event.violatedDirective}: ${event.blockedURI} ${event.sample}`));
            """);
        return appPage;
    }

    /// <summary>
    /// Fails the test when something was blocked. If the test failed on its own too, this
    /// failure is the one reported: a blocked script or style is the more basic problem.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        // A round trip to the page, so a violation reported just before the test ended has
        // reached us: the browser delivers its messages in order.
        await Page.EvaluateAsync("0");
        var violations = _violations.ToArray();
        await Context.CloseAsync();
        Assert.True(violations.Length == 0, "The browser blocked something the Content Security Policy forbids: " + string.Join("; ", violations));
    }
}
