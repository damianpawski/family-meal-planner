using System.Globalization;
using System.Text.RegularExpressions;
using Bunit;
using MealPlanner.UI;
using MealPlanner.UI.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace MealPlanner.ComponentTests.Pages;

public sealed partial class AboutTests : BunitContext
{
    [GeneratedRegex(@"^Version \d+\.\d+\.\d+(-[0-9A-Za-z.-]+)? · \d{1,2} [A-Z][a-z]{2} \d{4}$")]
    private static partial Regex VersionAndDate();

    // One date in each month: a culture can spell a month differently ("Sept" in en-GB for
    // September), and the line must not.
    public static TheoryData<int> Months => [.. Enumerable.Range(1, 12)];

    [Theory]
    [MemberData(nameof(Months))]
    public void UPD_06_about_shows_version_and_date(int month)
    {
        var line = RenderAbout(new BuildInfo("1.4.2", new DateTimeOffset(2026, month, 12, 10, 0, 0, TimeSpan.Zero)));

        Assert.Matches(VersionAndDate(), line);
        Assert.Equal($"Version 1.4.2 · 12 {CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(month)} 2026", line);
    }

    [Fact]
    public void UPD_06_about_shows_the_version_of_a_prerelease()
    {
        var line = RenderAbout(new BuildInfo("0.0.0-alpha.0.7", new DateTimeOffset(2026, 9, 3, 10, 0, 0, TimeSpan.Zero)));

        Assert.Matches(VersionAndDate(), line);
        Assert.Equal("Version 0.0.0-alpha.0.7 · 3 Sep 2026", line);
    }

    // The date of the commit as its author's clock showed it, not converted to this machine's.
    [Fact]
    public void About_shows_the_commit_date_in_the_time_zone_it_was_made_in()
    {
        var line = RenderAbout(new BuildInfo("1.0.0", new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.FromHours(-5))));

        Assert.Equal("Version 1.0.0 · 31 Dec 2026", line);
    }

    [Fact]
    public void A_local_build_adds_its_build_stamp_after_the_date()
    {
        var line = RenderAbout(new BuildInfo("0.0.0-alpha.0.7", new DateTimeOffset(2026, 9, 3, 10, 0, 0, TimeSpan.Zero), "14:32:05"));

        Assert.Equal("Version 0.0.0-alpha.0.7 · 3 Sep 2026 · build 14:32:05", line);
    }

    [Fact]
    public void About_has_a_back_arrow_to_the_family_tab()
    {
        Services.AddSingleton(new BuildInfo("1.0.0", null));

        var back = Render<About>().Find("a.back");

        Assert.Equal("family", back.GetAttribute("href"));
        Assert.Equal("Back to Family", back.GetAttribute("aria-label"));
    }

    private string RenderAbout(BuildInfo build)
    {
        Services.AddSingleton(build);
        return Render<About>().Find(".about-version").TextContent;
    }
}
