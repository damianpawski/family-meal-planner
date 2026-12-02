using Bunit;
using MealPlanner.UI.Pages;

namespace MealPlanner.ComponentTests.Pages;

public sealed class FamilyTests : BunitContext
{
    [Fact]
    public void The_family_page_links_to_about()
    {
        var page = Render<Family>();

        var about = page.Find("a.row");
        Assert.Equal("About", about.TextContent);
        Assert.Equal("family/about", about.GetAttribute("href"));
    }
}
