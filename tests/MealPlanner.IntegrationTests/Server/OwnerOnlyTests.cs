using System.Net;
using MealPlanner.Data;
using MealPlanner.Server;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.IntegrationTests.Server;

public sealed class OwnerOnlyTests(PostgresFixture postgres)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ACC_04_every_owner_only_endpoint_refuses_a_non_owner_with_403()
    {
        var owner = await postgres.CreateMemberAsync();
        var leo = await postgres.AddMemberAsync(owner.FamilyId, "Leo");
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, leo.Email, leo.Password);
        var found = OwnerOnlyEndpoints(server.Services);

        var notRefused = new List<string>();
        foreach (var (method, endpoint) in found)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), PathOf(endpoint.RoutePattern))
            {
                // An endpoint that reads JSON is only chosen for a request that sends JSON, and
                // without it the request would never get as far as being refused.
                Content = JsonContent.Create(new { }),
            };
            using var response = await browser.Client.SendAsync(request, Cancellation);
            if (response.StatusCode != HttpStatusCode.Forbidden)
            {
                notRefused.Add($"{method} {endpoint.RoutePattern.RawText} answered {(int)response.StatusCode}");
            }
        }

        // So that a search that finds nothing can't pass.
        Assert.NotEmpty(found);
        Assert.Empty(notRefused);
    }

    [Fact]
    public async Task ACC_04_the_reflection_test_finds_a_new_owner_only_endpoint()
    {
        await using var server = Server();
        using var client = server.CreateClient();

        var found = OwnerOnlyEndpoints(server.Services).Select(item => $"{item.Method} {item.Endpoint.RoutePattern.RawText}").ToList();

        Assert.Contains("POST /api/test/owner-thing", found);
        Assert.Contains("DELETE /api/test/owner-thing/{id:guid}", found);
        Assert.DoesNotContain("GET /api/test/everyone", found);
    }

    [Fact]
    public async Task ACC_04_the_owner_is_let_through_where_a_non_owner_is_not()
    {
        var owner = await postgres.CreateMemberAsync();
        var leo = await postgres.AddMemberAsync(owner.FamilyId, "Leo");
        await using var server = Server();
        using var asOwner = await Browser.SignedInAsync(server, owner.Email, owner.Password);
        using var asLeo = await Browser.SignedInAsync(server, leo.Email, leo.Password);

        using var fromOwner = await asOwner.Client.PostAsync("/api/test/owner-thing", content: null, Cancellation);
        using var fromLeo = await asLeo.Client.PostAsync("/api/test/owner-thing", content: null, Cancellation);

        Assert.Equal(HttpStatusCode.OK, fromOwner.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, fromLeo.StatusCode);
        Assert.Equal("application/problem+json", fromLeo.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ACC_04_a_change_of_owner_takes_effect_on_the_next_request()
    {
        var owner = await postgres.CreateMemberAsync();
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, owner.Email, owner.Password);
        using var before = await browser.Client.PostAsync("/api/test/owner-thing", content: null, Cancellation);

        // As a hand-over will: the person stays signed in, with the same cookie.
        await using (var db = postgres.CreateDbContext())
        {
            await db.Set<Person>().IgnoreQueryFilters().Where(person => person.Id == owner.PersonId)
                .ExecuteUpdateAsync(set => set.SetProperty(person => person.IsOwner, false), Cancellation);
        }

        using var after = await browser.Client.PostAsync("/api/test/owner-thing", content: null, Cancellation);

        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, after.StatusCode);
    }

    // The endpoints a test adds stand in for the ones later tasks bring, mapped as the app maps its own.
    private ServerFactory Server() => new(
        settings: new Dictionary<string, string> { ["ConnectionStrings:mealplanner"] = postgres.ConnectionString },
        endpoints: endpoints =>
        {
            var api = endpoints.MapApiGroup();
            api.MapPost("/test/owner-thing", () => "done").RequireOwner();
            api.MapDelete("/test/owner-thing/{id:guid}", (Guid id) => id).RequireOwner();
            api.MapGet("/test/everyone", () => "hello");
        });

    // Every endpoint the server maps that asks for the owner policy, once for each method it answers.
    private static List<(string Method, RouteEndpoint Endpoint)> OwnerOnlyEndpoints(IServiceProvider services) =>
    [
        .. TestRoutes.AllEndpoints(services)
            .Where(endpoint => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => data.Policy == OwnerOnly.Policy))
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [HttpMethods.Get])
                .Select(method => (method, endpoint))),
    ];

    // A path the router matches: a made-up id for every parameter, so nothing is found and
    // nothing could be changed.
    private static string PathOf(RoutePattern pattern) =>
        "/" + string.Join('/', pattern.PathSegments.Select(segment => string.Concat(segment.Parts.Select(part => part switch
        {
            RoutePatternLiteralPart literal => literal.Content,
            RoutePatternParameterPart => Guid.NewGuid().ToString(),
            _ => throw new NotSupportedException($"A path segment of {pattern.RawText} isn't one of the two the app uses."),
        }))));
}
