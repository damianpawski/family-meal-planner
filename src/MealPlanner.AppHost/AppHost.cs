using MealPlanner.Data;
using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// An explicit dev-only password, from appsettings.Development.json. A generated one would
// live in user secrets, and losing them would lock the data volume.
var postgresPassword = builder.AddParameter("postgres-password", secret: true);
var postgres = builder.AddPostgres("postgres", password: postgresPassword)
    .WithImage(PostgresImage.Name, PostgresImage.Tag);
// The end-to-end tests start a database of their own, so they neither need nor touch the
// developer's data.
if (!builder.Configuration.GetValue<bool>("AppHost:Ephemeral"))
{
    postgres.WithDataVolume();
}

var database = postgres.AddDatabase("mealplanner");

builder.AddMailPit("mailpit");

// The server never changes the schema (D6): `mealplanner migrate` runs first, on its own,
// and the server starts only once it has finished successfully.
var migrate = builder.AddProject<Projects.MealPlanner_Server>("migrate", launchProfileName: null)
    .WithArgs("migrate")
    .WithReference(database)
    .WaitFor(database);

if (builder.Configuration.GetValue<bool>("AppHost:Published"))
{
    AddPublishedServer(builder, database, migrate);
}
else
{
    builder.AddProject<Projects.MealPlanner_Server>("server")
        .WithHttpHealthCheck("/health")
        .WaitForCompletion(migrate);
}

builder.Build().Run();

// The `published` launch profile (D7): the phone and the end-to-end tests use a published,
// Production-mode build, because the caching service worker only replaces the development one
// on publish, and a Development server behind a public tunnel would show developer exception
// pages to anyone with the URL. Hot reload is for the normal mode above.
static void AddPublishedServer(
    IDistributedApplicationBuilder builder,
    IResourceBuilder<PostgresDatabaseResource> database,
    IResourceBuilder<ProjectResource> migrate)
{
    var repoRoot = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", ".."));
    var serverProject = Path.Combine(repoRoot, "src", "MealPlanner.Server", "MealPlanner.Server.csproj");
    // The end-to-end tests publish to a folder of their own, so a published server a developer
    // is running (and has locked) doesn't stop them.
    var publishDirectory = Path.Combine(repoRoot, "artifacts", builder.Configuration["AppHost:PublishDirectory"] ?? "published");

    var publish = builder.AddExecutable("publish", "dotnet", repoRoot,
        "publish", serverProject, "--configuration", "Release", "--output", publishDirectory);

    // A fixed port, because the tunnel forwards to it and its URL must never change.
    var server = builder.AddExecutable("server", "dotnet", publishDirectory, "mealplanner.dll")
        // Both, because DOTNET_ENVIRONMENT wins when both are set, and the AppHost's own
        // Development value would otherwise reach the server through it.
        .WithEnvironment("DOTNET_ENVIRONMENT", "Production")
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Production")
        // No port setting (the end-to-end tests) means any free port.
        .WithHttpEndpoint(port: builder.Configuration.GetValue<int?>("AppHost:PublishedPort"), env: "ASPNETCORE_HTTP_PORTS")
        // /health exists only in Development (ServiceDefaults); ping answers in Production too.
        .WithHttpHealthCheck("/api/ping")
        .WithReference(database)
        .WaitForCompletion(publish)
        .WaitForCompletion(migrate);

    // The named Dev Tunnel from the M0 spike, created once by hand (README). It reaches only
    // this resource: the development server is never behind it.
    // No tunnel id (the end-to-end tests) means no tunnel.
    var tunnelId = builder.Configuration["AppHost:TunnelId"];
    if (!string.IsNullOrEmpty(tunnelId))
    {
        builder.AddExecutable("tunnel", "devtunnel", repoRoot, "host", tunnelId)
            .WaitFor(server);
    }
}
