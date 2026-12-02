using System.Text.RegularExpressions;
using MealPlanner.Client;
using MealPlanner.UI;

namespace MealPlanner.ComponentTests;

public sealed partial class BuildInfoTests
{
    [GeneratedRegex(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$")]
    private static partial Regex Version();

    // The build puts both into the app's assembly, the client; this proves the build did, in whatever way it
    // got them: git here and in CI, the build properties in a Docker build.
    [Fact]
    public void The_client_assembly_carries_its_version_and_the_date_of_its_commit()
    {
        var build = BuildInfo.FromAssembly(typeof(App).Assembly);

        // No +<commit hash>: About shows the version alone.
        Assert.Matches(Version(), build.Version);
        Assert.NotNull(build.CommitDate);
        Assert.True(build.CommitDate > new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    }
}
