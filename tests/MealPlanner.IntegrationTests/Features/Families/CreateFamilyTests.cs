using MealPlanner.Data;
using MealPlanner.Server;
using MealPlanner.Server.Email;
using MealPlanner.Server.Features.Families.CreateFamily;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MealPlanner.IntegrationTests.Features.Families;

// The tests share one database, so each invites addresses of its own.
public sealed class CreateFamilyTests(PostgresFixture postgres) : IDisposable
{
    private readonly string _email = $"maria.{Guid.NewGuid():N}@example.com";
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly RecordingSender _sender = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ACC_10_create_family_makes_the_family_and_emails_the_owner_an_invite()
    {
        var exitCode = await CreateAsync("Rivera", _email, "Europe/Warsaw");

        Assert.Equal(0, exitCode);
        var (family, invite) = Assert.Single(await ReadInvitedAsync(_email));
        Assert.Equal(("Rivera", "Europe/Warsaw"), (family.Name, family.TimeZone));
        Assert.True(invite.IsOwnerInvite);
        var email = Assert.Single(_sender.Sent);
        Assert.Equal(_email, email.To);
        Assert.Contains("https://meals.example.com/join#", email.Body, StringComparison.Ordinal);
        Assert.Contains("Rivera", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACC_10_create_family_makes_a_second_family_when_one_already_exists()
    {
        await CreateAsync("Rivera", _email, "Europe/Warsaw");

        var exitCode = await CreateAsync("Rivera", _email, "Europe/Warsaw");

        Assert.Equal(0, exitCode);
        Assert.Equal(2, (await ReadInvitedAsync(_email)).Select(i => i.Family.Id).Distinct().Count());
    }

    [Fact]
    public async Task ACC_10_a_failed_send_is_reported_and_the_invite_stays()
    {
        _sender.Failure = new IOException("The mail server hung up.");

        var exitCode = await CreateAsync("Rivera", _email, "Europe/Warsaw");

        Assert.Equal(CreateFamilyHandler.Failed, exitCode);
        Assert.Contains("wasn't sent: The mail server hung up.", _error.ToString(), StringComparison.Ordinal);
        Assert.Single(await ReadInvitedAsync(_email));
    }

    [Fact]
    public async Task ACC_10_no_api_path_creates_a_family()
    {
        // A database of its own, so any family in it came from these requests.
        var connectionString = postgres.ConnectionStringFor("no_api_family");
        var options = new DbContextOptionsBuilder<MealPlannerDbContext>();
        options.UseMealPlannerDatabase(connectionString);
        await using var db = new MealPlannerDbContext(options.Options);
        await db.Database.MigrateAsync(Cancellation);
        await using var server = new ServerFactory(
            settings: new Dictionary<string, string> { ["ConnectionStrings:mealplanner"] = connectionString });
        // With the antiforgery token, so that the requests reach the endpoints.
        using var browser = await Browser.OpenAsync(server);
        var mapped = server.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => "/" + endpoint.RoutePattern.RawText!.TrimStart('/'))
            .Where(path => path.StartsWith("/api/", StringComparison.Ordinal));

        foreach (var path in mapped.Concat(["/api/families", "/api/family", "/api/create-family"]))
        {
            var body = new { name = "Rivera", owner = _email, timeZone = "Europe/Warsaw" };
            using var response = await browser.Client.PostAsJsonAsync(path, body, Cancellation);
        }

        Assert.Equal(0, await db.Set<Family>().IgnoreQueryFilters().CountAsync(Cancellation));
    }

    [Fact]
    public async Task ACC_11_create_family_refuses_an_email_that_already_has_an_account()
    {
        await using (var db = postgres.CreateDbContext())
        {
            db.Add(TestAccounts.New(_email));
            await db.SaveChangesAsync(Cancellation);
        }

        var exitCode = await CreateAsync("Rivera", _email.ToUpperInvariant(), "Europe/Warsaw");

        Assert.Equal(CreateFamilyHandler.Failed, exitCode);
        Assert.Contains("already has an account", _error.ToString(), StringComparison.Ordinal);
        Assert.Empty(await ReadInvitedAsync(_email.ToUpperInvariant()));
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task DOM_24_only_iana_zone_ids_are_stored_and_windows_names_and_unknown_zones_are_refused()
    {
        foreach (var zone in new[] { "Central Standard Time", "Mars/Olympus", "europe/warsaw" })
        {
            Assert.Equal(ServerCommands.Refused, await CreateAsync("Rivera", _email, zone));
        }

        Assert.Empty(await ReadInvitedAsync(_email));

        Assert.Equal(0, await CreateAsync("Rivera", _email, "Europe/Warsaw"));
        Assert.Equal("Europe/Warsaw", Assert.Single(await ReadInvitedAsync(_email)).Family.TimeZone);
    }

    [Fact]
    public async Task LIM_08_family_name_over_80_characters_is_refused()
    {
        // As a person counts them (SEC-03): each of these takes two UTF-16 units.
        var longest = string.Concat(Enumerable.Repeat("🍲", 80));

        Assert.Equal(ServerCommands.Refused, await CreateAsync(longest + "a", _email, "Europe/Warsaw"));
        Assert.Empty(await ReadInvitedAsync(_email));
        Assert.Equal(0, await CreateAsync(longest, _email, "Europe/Warsaw"));
    }

    public void Dispose()
    {
        _output.Dispose();
        _error.Dispose();
    }

    private Task<int> CreateAsync(string name, string owner, string timeZone) => CreateFamilyCommand.RunAsync(
        ["--name", name, "--owner", owner, "--time-zone", timeZone],
        _output,
        _error,
        builder =>
        {
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:mealplanner"] = postgres.ConnectionString,
                ["Email:Host"] = "localhost",
                ["Email:Port"] = "1",
                ["Email:Security"] = "None",
                ["Email:From"] = "mealplanner@example.com",
                ["PublicBaseUrl"] = "https://meals.example.com",
            });
            builder.Services.AddSingleton<IEmailSender>(_sender);
        });

    private async Task<List<(Family Family, Invite Invite)>> ReadInvitedAsync(string email)
    {
        await using var db = postgres.CreateDbContext();
        var invited = await db.Set<Invite>().IgnoreQueryFilters()
            .Where(invite => invite.Email == email)
            .Join(db.Set<Family>().IgnoreQueryFilters(), invite => invite.FamilyId, family => family.Id, (invite, family) => new { family, invite })
            .ToListAsync(Cancellation);
        return [.. invited.Select(row => (row.family, row.invite))];
    }

    private sealed class RecordingSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];

        public Exception? Failure { get; set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            if (Failure is not null)
            {
                return Task.FromException(Failure);
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
