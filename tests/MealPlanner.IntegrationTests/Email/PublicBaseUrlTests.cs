namespace MealPlanner.IntegrationTests.Email;

public sealed class PublicBaseUrlTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Email_links_use_the_public_base_url_not_the_request_host()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test/invite-email");
        // Both ways a caller can claim another host: the header itself, and the proxy's, which
        // the server believes from loopback.
        request.Headers.Host = "attacker.example.net";
        request.Headers.Add("X-Forwarded-Host", "attacker.example.net");

        using var response = await client.SendAsync(request, Cancellation);
        var body = await response.Content.ReadAsStringAsync(Cancellation);

        Assert.Contains("https://meals.example.com/join#", body, StringComparison.Ordinal);
        Assert.DoesNotContain("attacker.example.net", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Server_refuses_to_start_without_a_public_base_url()
    {
        await using var server = new ServerFactory(settings: new Dictionary<string, string> { ["PublicBaseUrl"] = "" });

        var failure = Assert.Throws<InvalidOperationException>(() => server.CreateClient());

        Assert.Contains("PublicBaseUrl", failure.Message, StringComparison.Ordinal);
    }
}
