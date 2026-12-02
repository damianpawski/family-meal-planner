using System.Security.Cryptography;
using System.Text;
using MealPlanner.Server;
using Microsoft.Extensions.FileProviders;

namespace MealPlanner.UnitTests.Server;

public sealed class SecurityHeadersTests : IDisposable
{
    private const string ImportMap = "{\n  \"imports\": {\n    \"./_framework/dotnet.js\": \"./_framework/dotnet.abc123.js\"\n  }\n}";

    private readonly string _webRoot = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_webRoot, recursive: true);

    // The browser hashes the import map as its HTML parser read it, and the parser turns every
    // CRLF and lone CR into LF. A client built on Windows has CRLF; one built on Linux doesn't.
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void Import_map_is_hashed_with_every_line_ending_as_LF(string lineEnding)
    {
        File.WriteAllText(
            Path.Combine(_webRoot, "index.html"),
            $"<html><head><script type=\"importmap\">{ImportMap.Replace("\n", lineEnding, StringComparison.Ordinal)}</script></head></html>");
        using var files = new PhysicalFileProvider(_webRoot);

        var policy = SecurityHeaders.ContentSecurityPolicy(files, development: false);

        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(ImportMap)));
        Assert.Contains($"script-src 'self' 'wasm-unsafe-eval' 'sha256-{hash}';", policy, StringComparison.Ordinal);
    }

    [Fact]
    public void Server_without_an_index_html_refuses_to_start()
    {
        using var files = new PhysicalFileProvider(_webRoot);

        Assert.Throws<InvalidOperationException>(() => SecurityHeaders.ContentSecurityPolicy(files, development: false));
    }
}
