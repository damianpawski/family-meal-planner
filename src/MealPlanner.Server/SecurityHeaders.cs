using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.FileProviders;

namespace MealPlanner.Server;

/// <summary>
/// The Content Security Policy and the other security headers, on every response (SEC-05,
/// ADR 14). One middleware in the app, not the reverse proxy, so every environment sends the
/// same headers and the tests see what the phone sees.
/// </summary>
internal static partial class SecurityHeaders
{
    [GeneratedRegex(@"<script\s+type=""importmap""\s*>(?<content>.*?)</script>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex ImportMap();

    /// <summary>
    /// Must be added early. The headers are set as the response starts, so they're on what
    /// the exception handler writes after it has cleared the response, and on what the static
    /// files write themselves.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this WebApplication app)
    {
        var development = app.Environment.IsDevelopment();
        var contentSecurityPolicy = ContentSecurityPolicy(app.Environment.WebRootFileProvider, development);

        return app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.ContentSecurityPolicy = contentSecurityPolicy;
                headers.XContentTypeOptions = "nosniff";
                headers.Append("Referrer-Policy", "no-referrer");
                // Turns off what the app never uses, so a script that got in couldn't use it
                // either. A photo from the camera comes through a file input, which this
                // doesn't affect (ADR 14).
                headers.Append("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
                if (!development)
                {
                    // A browser ignores it on plain HTTP, so it costs nothing behind the proxy.
                    headers.StrictTransportSecurity = "max-age=31536000";
                }

                return Task.CompletedTask;
            });

            await next(context);
        });
    }

    /// <summary>
    /// The policy of ADR 14. The import map in index.html is the one inline script it allows,
    /// by its hash. Browsers don't load an import map from a file, and its content changes
    /// with every build, so the hash is worked out from the index.html the server serves.
    /// </summary>
    internal static string ContentSecurityPolicy(IFileProvider webRoot, bool development)
    {
        var script = "'self' 'wasm-unsafe-eval'";
        var importMap = ImportMapHash(webRoot);
        if (importMap is not null)
        {
            script += $" '{importMap}'";
        }

        // The hot reload of a development run talks over a websocket; nothing else is added.
        var connect = development ? "'self' ws://localhost:* wss://localhost:*" : "'self'";

        return $"default-src 'self'; script-src {script}; style-src 'self'; img-src 'self' data:; "
            + $"connect-src {connect}; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    }

    private static string? ImportMapHash(IFileProvider webRoot)
    {
        var index = webRoot.GetFileInfo("index.html");
        if (!index.Exists)
        {
            // Without it every script of the app would be blocked, and the cause would be
            // hard to find in a browser.
            throw new InvalidOperationException("The web root has no index.html, so the Content Security Policy can't be worked out. Publish the client with the server.");
        }

        using var reader = new StreamReader(index.CreateReadStream(), Encoding.UTF8);
        var match = ImportMap().Match(reader.ReadToEnd());
        if (!match.Success)
        {
            return null;
        }

        // The browser hashes the script as its HTML parser read it, and the parser turns every
        // CRLF and lone CR into LF. A file built on Windows has CRLF, so the hash of its bytes
        // would be one the browser never computes, and it would block the import map.
        var content = match.Groups["content"].Value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        return "sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }
}
