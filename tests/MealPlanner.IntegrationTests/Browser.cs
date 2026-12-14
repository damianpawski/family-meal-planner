using System.Net;
using Microsoft.Net.Http.Headers;

namespace MealPlanner.IntegrationTests;

/// <summary>
/// What a test uses to talk to the server as the app in a browser does: it keeps the cookies
/// it is given. It is written here because the .NET cookie
/// container sends no Secure cookie over the plain HTTP the test server listens on. It never
/// drops an expired cookie, so what a test sees refused was refused by the server.
/// </summary>
internal sealed class Browser : IDisposable
{
    private readonly Dictionary<string, (string Value, string Path)> _cookies = [];

    public Browser(ServerFactory server)
    {
        using var probe = server.CreateClient();
        Client = new HttpClient(new Cookies(this)) { BaseAddress = probe.BaseAddress };
    }

    public HttpClient Client { get; }

    /// <summary>A signed-out browser, as the sign-in screen is.</summary>
    public static Task<Browser> OpenAsync(ServerFactory server) => Task.FromResult(new Browser(server));

    public static async Task<Browser> SignedInAsync(ServerFactory server, string email, string password)
    {
        var browser = await OpenAsync(server);
        await browser.StartSessionAsync(email, password);
        return browser;
    }

    /// <summary>Signs in, which has to work.</summary>
    public async Task StartSessionAsync(string email, string password)
    {
        using var response = await SignInAsync(email, password);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    public Task<HttpResponseMessage> SignInAsync(string email, string password) =>
        Client.PostAsJsonAsync("/api/session", new { email, password }, TestContext.Current.CancellationToken);

    public bool Has(string cookie) => _cookies.ContainsKey(cookie);

    public void Dispose() => Client.Dispose();

    private sealed class Cookies(Browser browser) : DelegatingHandler(new SocketsHttpHandler { UseCookies = false })
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            var sent = browser._cookies.Where(cookie => path.StartsWith(cookie.Value.Path, StringComparison.Ordinal))
                .Select(cookie => $"{cookie.Key}={cookie.Value.Value}")
                .ToList();
            if (sent.Count > 0)
            {
                request.Headers.Add("Cookie", string.Join("; ", sent));
            }

            var response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.TryGetValues("Set-Cookie", out var headers))
            {
                foreach (var cookie in SetCookieHeaderValue.ParseList([.. headers]))
                {
                    if (cookie.Value.Length == 0)
                    {
                        browser._cookies.Remove(cookie.Name.ToString());
                    }
                    else
                    {
                        browser._cookies[cookie.Name.ToString()] = (cookie.Value.ToString(), cookie.Path.ToString());
                    }
                }
            }

            return response;
        }
    }
}
