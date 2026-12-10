using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MealPlanner.AppHost;

namespace MealPlanner.IntegrationTests.Email;

/// <summary>
/// A real Mailpit, on the same image as the AppHost, with its HTTP API to read what arrived.
/// </summary>
public sealed class MailpitFixture : IAsyncLifetime
{
    private const int SmtpPort = 1025;
    private const int HttpPort = 8025;

    private readonly IContainer _container = new ContainerBuilder(MailpitImage.Reference)
        .WithPortBinding(SmtpPort, assignRandomHostPort: true)
        .WithPortBinding(HttpPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(HttpPort).ForPath("/readyz")))
        .Build();

    private HttpClient? _api;

    /// <summary>The settings that make a server send its email here.</summary>
    public Dictionary<string, string> ServerSettings => new()
    {
        ["Email:Host"] = _container.Hostname,
        ["Email:Port"] = _container.GetMappedPublicPort(SmtpPort).ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>The messages in the inbox that were sent to this address.</summary>
    internal async Task<IReadOnlyList<ReceivedEmail>> MessagesToAsync(string address, CancellationToken cancellationToken)
    {
        var search = await _api!.GetFromJsonAsync<SearchResult>($"api/v1/search?query={Uri.EscapeDataString($"to:{address}")}", cancellationToken);
        var messages = new List<ReceivedEmail>();
        foreach (var found in search!.Messages)
        {
            messages.Add((await _api!.GetFromJsonAsync<ReceivedEmail>($"api/v1/message/{found.ID}", cancellationToken))!);
        }

        return messages;
    }

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        _api = new HttpClient { BaseAddress = new Uri($"http://{_container.Hostname}:{_container.GetMappedPublicPort(HttpPort)}/") };
    }

    public async ValueTask DisposeAsync()
    {
        _api?.Dispose();
        await _container.DisposeAsync();
    }

    // Mailpit's own names, so the JSON binds without attributes.
    internal sealed record ReceivedEmail(Mailbox From, IReadOnlyList<Mailbox> To, string Subject, string Text, string HTML);

    internal sealed record Mailbox(string Name, string Address);

    private sealed record SearchResult(IReadOnlyList<Found> Messages);

    private sealed record Found(string ID);
}
