namespace MealPlanner.Data;

/// <summary>
/// A row of a family table. Every read of one is filtered to the current family (ADR 6).
/// </summary>
public interface IFamilyRow
{
    Guid FamilyId { get; }
}
