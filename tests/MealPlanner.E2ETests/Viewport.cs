using Microsoft.Playwright;

namespace MealPlanner.E2ETests;

/// <summary>The two screen sizes the plan tests at: the phone's 360 px width and a desktop.</summary>
public sealed record Viewport(string Name, ViewportSize Size)
{
    public static Viewport Phone { get; } = new("360 px", new ViewportSize { Width = 360, Height = 740 });

    public static Viewport Desktop { get; } = new("desktop", new ViewportSize { Width = 1280, Height = 800 });

    public static TheoryData<Viewport> Both => [Phone, Desktop];

    public override string ToString() => Name;
}
