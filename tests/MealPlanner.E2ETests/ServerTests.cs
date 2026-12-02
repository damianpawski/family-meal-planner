using System.Net;

namespace MealPlanner.E2ETests;

public sealed class ServerTests(PublishedApp app)
{
    // The endpoints the integration tests add to prove the guardrails have no code in the app
    // (M0 task 6). A GET for /test/throw gets the app's index.html like any path that isn't a
    // file, which is the client's router's to answer; what it must not do is run something.
    [Fact]
    public async Task Test_endpoints_are_absent_from_the_real_server()
    {
        using var client = new HttpClient { BaseAddress = app.BaseAddress };

        using var throwing = await client.GetAsync("/test/throw", TestContext.Current.CancellationToken);
        using var echo = await client.PostAsync("/test/echo", new StringContent("body"), TestContext.Current.CancellationToken);

        Assert.NotEqual(HttpStatusCode.InternalServerError, throwing.StatusCode);
        Assert.Equal("text/html", throwing.Content.Headers.ContentType?.MediaType);
        // Only a GET gets the fallback, so a POST has nowhere to go: no route (404) or no POST on the one
        // that matches (405). It must not be a success.
        Assert.True(echo.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, $"POST /test/echo answered {echo.StatusCode}.");
    }
}
