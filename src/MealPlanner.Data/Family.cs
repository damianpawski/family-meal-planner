namespace MealPlanner.Data;

public sealed class Family
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>
    /// 1 to 80 characters (LIM-08). Names have no column length: Postgres counts code points
    /// and the limit counts characters as a person sees them (SEC-03), so a column limit
    /// would refuse names the app must accept.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>An IANA id such as Europe/Warsaw (DOM-24).</summary>
    public required string TimeZone { get; set; }

    /// <summary>The family's running counter, which every write bumps (sync contract §1).</summary>
    public long ChangeCounter { get; set; }

    /// <summary>The counter of the last change to the family's own settings.</summary>
    public long Counter { get; set; }

    /// <summary>A person's id, or empty for the system. A label, not a link (ADR 10).</summary>
    public Guid? UpdatedBy { get; set; }
}
