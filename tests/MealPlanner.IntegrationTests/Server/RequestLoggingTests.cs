using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MealPlanner.IntegrationTests.Server;

public sealed class RequestLoggingTests
{
    private const string Category = "Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware";
    // The trace id the caller sends, so the test knows which trace the log line must be in.
    private const string TraceId = "4bf92f3577b34da6a3ce929d0e0e4736";

    [Fact]
    public async Task Each_request_is_logged_once_in_its_trace_with_method_path_status_and_duration()
    {
        var entry = await LogEntryForAsync(new HttpRequestMessage(HttpMethod.Get, "/api/ping"));

        Assert.Contains("Method: GET", entry.Message, StringComparison.Ordinal);
        Assert.Contains("Path: /api/ping", entry.Message, StringComparison.Ordinal);
        Assert.Contains("StatusCode: 200", entry.Message, StringComparison.Ordinal);
        Assert.Contains("Duration: ", entry.Message, StringComparison.Ordinal);
        Assert.Equal(TraceId, entry.TraceId);
    }

    // Any of these can carry a password, a code or what someone typed.
    [Fact]
    public async Task Request_log_leaves_out_the_query_string_headers_and_body()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/typo?code=query-value")
        {
            Content = new StringContent("body-value"),
        };
        request.Headers.Add("User-Agent", "header-value");

        var entry = await LogEntryForAsync(request);

        Assert.DoesNotContain("query-value", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("header-value", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("body-value", entry.Message, StringComparison.Ordinal);
    }

    // The AppHost asks /health over and over, which would bury the requests worth reading.
    // Both endpoints exist only in Development.
    [Theory]
    [InlineData("/health")]
    [InlineData("/alive")]
    public async Task Development_health_checks_are_not_logged(string path)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var log = new RequestLog();
        await using var server = new ServerFactory(
            services: services => services.AddSingleton<ILoggerProvider>(log),
            environment: Environments.Development);
        using var client = server.CreateClient();

        using (var health = await client.GetAsync(path, cancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        }

        // A request that is logged, sent second, so there's something to wait for.
        using (await client.GetAsync("/api/ping", cancellationToken))
        {
        }

        await log.Written.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);

        var entry = Assert.Single(log.Entries);
        Assert.Contains("Path: /api/ping", entry.Message, StringComparison.Ordinal);
    }

    /// <summary>Sends the request to the real server and returns the one entry it logged.</summary>
    private static async Task<LogEntry> LogEntryForAsync(HttpRequestMessage request)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var log = new RequestLog();
        await using var server = new ServerFactory(services: services => services.AddSingleton<ILoggerProvider>(log));
        using var client = server.CreateClient();
        request.Headers.Add("traceparent", $"00-{TraceId}-00f067aa0ba902b7-01");

        using (request)
        using (await client.SendAsync(request, cancellationToken))
        {
        }

        // The entry is written as the request ends, which can be after the client has the response.
        await log.Written.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        return Assert.Single(log.Entries);
    }

    private sealed record LogEntry(string Message, string? TraceId);

    /// <summary>Keeps what the request logging middleware writes, with the trace it was written in.</summary>
    private sealed class RequestLog : ILoggerProvider, ILogger
    {
        private readonly TaskCompletionSource _written = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ConcurrentQueue<LogEntry> Entries { get; } = new();

        public Task Written => _written.Task;

        public ILogger CreateLogger(string categoryName) =>
            categoryName == Category ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Entries.Enqueue(new LogEntry(formatter(state, exception), Activity.Current?.TraceId.ToString()));
            _written.TrySetResult();
        }

        public void Dispose()
        {
        }
    }
}
