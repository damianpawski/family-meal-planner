using System.Net;
using Microsoft.AspNetCore.Mvc;

namespace MealPlanner.IntegrationTests.Server;

public sealed class RequestSizeTests
{
    private const int Limit = 64 * 1024;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SEC_02_ordinary_request_over_64KB_is_refused_with_413(bool chunked)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        using var response = await client.PostAsync("/test/echo", Body(Limit + 1, chunked), cancellationToken);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        Assert.Equal((int)HttpStatusCode.RequestEntityTooLarge, problem?.Status);
        // The caller's mistake, not an error of ours, so there's no ref to look up.
        Assert.False(problem?.Extensions.ContainsKey("ref"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SEC_02_request_under_limit_is_accepted(bool chunked)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        using var response = await client.PostAsync("/test/echo", Body(Limit, chunked), cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Limit.ToString(System.Globalization.CultureInfo.InvariantCulture), await response.Content.ReadAsStringAsync(cancellationToken));
    }

    /// <summary>
    /// A body of that many bytes, sent with a Content-Length or, when the length isn't known
    /// up front, chunked.
    /// </summary>
    private static HttpContent Body(int bytes, bool chunked) => chunked
        ? new StreamContent(new UnknownLengthStream(new byte[bytes]))
        : new ByteArrayContent(new byte[bytes]);

    /// <summary>A stream that can't say how long it is, so HttpClient sends it chunked.</summary>
    private sealed class UnknownLengthStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();
    }
}
