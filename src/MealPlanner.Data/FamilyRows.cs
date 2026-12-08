namespace MealPlanner.Data;

/// <summary>
/// A row of a family table. Every read of one is filtered to the current family (ADR 6).
/// </summary>
public interface IFamilyRow
{
    Guid FamilyId { get; }
}

/// <summary>A record that says which write changed it last, and who made that write (ADR 5).</summary>
public interface IStampedRecord
{
    long Counter { get; set; }

    /// <summary>A person's id, or empty for the system. A label, not a link (ADR 10).</summary>
    Guid? UpdatedBy { get; set; }
}

/// <summary>A family's record, which a phone keeps and has to be told about when it is deleted.</summary>
public interface IFamilyRecord : IFamilyRow, IStampedRecord
{
    Guid Id { get; }
}
