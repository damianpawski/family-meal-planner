using Bunit;
using MealPlanner.UI.Layout;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components;

namespace MealPlanner.ComponentTests.Layout;

public sealed class TabBarTests : BunitContext
{
    [Theory]
    [InlineData("/", "Week")]
    [InlineData("/recipes", "Recipes")]
    [InlineData("/shopping", "Shopping")]
    [InlineData("/family", "Family")]
    // Family stays marked on its About page.
    [InlineData("/family/about", "Family")]
    public void The_tab_bar_marks_the_tab_of_the_current_page_active(string path, string activeTab)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(path);

        var tabBar = Render<TabBar>();

        var active = tabBar.FindAll("a.tab.active");
        Assert.Equal(activeTab, Assert.Single(active).TextContent);
    }

    [Fact]
    public void The_tab_bar_has_the_four_tabs_in_order()
    {
        var tabBar = Render<TabBar>();

        Assert.Equal(["Week", "Recipes", "Shopping", "Family"], tabBar.FindAll("a.tab").Select(tab => tab.TextContent));
    }
}
