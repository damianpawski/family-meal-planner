using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace MealPlanner.E2ETests;

public sealed partial class AboutTests(PublishedApp app)
{
    // The version and date of the plan's pattern, and the build stamp a local build adds.
    [GeneratedRegex(@"^Version \d+\.\d+\.\d+(-[0-9A-Za-z.-]+)? · \d{1,2} [A-Z][a-z]{2} \d{4}( · build \d{2}:\d{2}:\d{2})?$")]
    private static partial Regex VersionLine();

    [Theory]
    [MemberData(nameof(Viewport.Both), MemberType = typeof(Viewport))]
    public async Task UPD_06_about_is_reached_from_the_family_tab(Viewport viewport)
    {
        await using var session = await app.OpenAsync(viewport);
        await session.Page.GotoAsync("/");

        await session.Page.GetByRole(AriaRole.Link, new() { Name = "Family" }).ClickAsync();
        await session.Page.GetByRole(AriaRole.Link, new() { Name = "About" }).ClickAsync();

        await Assertions.Expect(session.Page).ToHaveURLAsync(VersionPage());
        await Assertions.Expect(session.Page.Locator(".about-version")).ToHaveTextAsync(VersionLine());
    }

    private static Regex VersionPage() => new("/family/about$");
}
