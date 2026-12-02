using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace MealPlanner.E2ETests;

public sealed class AccessibilityTests(PublishedApp app)
{
    public static TheoryData<Viewport, string, string> Screens()
    {
        var data = new TheoryData<Viewport, string, string>();
        foreach (var viewport in new[] { Viewport.Phone, Viewport.Desktop })
        {
            data.Add(viewport, "/", "Week");
            data.Add(viewport, "/recipes", "Recipes");
            data.Add(viewport, "/shopping", "Shopping");
            data.Add(viewport, "/family", "Family");
            data.Add(viewport, "/family/about", "About");
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public async Task Axe_finds_no_violations_on_the_screen(Viewport viewport, string path, string heading)
    {
        await using var session = await app.OpenAsync(viewport);
        await session.Page.GotoAsync(path);
        await Assertions.Expect(session.Page.Locator("h1")).ToHaveTextAsync(heading);

        var result = await session.Page.RunAxe();

        Assert.True(result.Violations.Length == 0, string.Join("; ", result.Violations.Select(violation => $"{violation.Id}: {violation.Help} ({violation.Nodes.Length})")));
    }
}
