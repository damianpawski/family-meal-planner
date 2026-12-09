# The server's image: the ASP.NET Core host with the WebAssembly app it serves. Nothing runs
# it until M4a; CI builds it on every pull request so the build without git (D4) is tested
# from the start. The build context is the repository root.
#
# docker build \
#   --build-arg SDK_VERSION="$(jq -r .sdk.version global.json)" \
#   --build-arg VERSION=1.4.2 \
#   --build-arg COMMIT_DATE=2026-10-12T09:30:00+00:00 \
#   --tag mealplanner .

# The SDK is the one global.json pins (D9): a different one would change the implicit packages
# and break the locked restore. The version is an argument, so there's one place to bump it,
# and a bump of global.json is all a dotnet-sdk pull request needs.
ARG SDK_VERSION
FROM mcr.microsoft.com/dotnet/sdk:${SDK_VERSION} AS build
WORKDIR /src

# .git isn't in the context (.dockerignore), so MinVer can't find the version and the build
# can't find the commit date. A Release build with neither fails (M0 task 7), so both are
# arguments with no default.
ARG VERSION
ARG COMMIT_DATE
RUN test -n "$VERSION" -a -n "$COMMIT_DATE" \
    || { echo "Pass --build-arg VERSION=<version> and --build-arg COMMIT_DATE=<ISO 8601 date of the commit>." >&2; exit 1; }

COPY global.json nuget.config Directory.Build.props Directory.Packages.props BannedSymbols.txt .editorconfig ./
COPY src/MealPlanner.Server src/MealPlanner.Server
COPY src/MealPlanner.Client src/MealPlanner.Client
COPY src/MealPlanner.Contracts src/MealPlanner.Contracts
COPY src/MealPlanner.UI src/MealPlanner.UI
COPY src/MealPlanner.Data src/MealPlanner.Data
COPY src/MealPlanner.ServiceDefaults src/MealPlanner.ServiceDefaults

# In locked mode, as CI restores: nothing changes until a version is bumped on purpose (ADR 12).
RUN dotnet restore src/MealPlanner.Server --locked-mode
RUN dotnet publish src/MealPlanner.Server --configuration Release --no-restore --output /app \
    -p:MinVerVersionOverride=$VERSION -p:CommitDate=$COMMIT_DATE

# How the runtime image is kept current is decided in M4a, when something runs it.
FROM mcr.microsoft.com/dotnet/aspnet:11.0.0 AS final
WORKDIR /app
COPY --from=build /app .
# The image's own user, not root.
USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "mealplanner.dll"]
