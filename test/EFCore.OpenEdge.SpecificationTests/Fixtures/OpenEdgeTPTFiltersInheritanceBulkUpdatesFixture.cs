namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Enables the upstream country filter on the TPT inheritance BulkUpdates model.</summary>
public sealed class OpenEdgeTPTFiltersInheritanceBulkUpdatesFixture : OpenEdgeTPTInheritanceBulkUpdatesFixture
{
    /// <inheritdoc />
    public override bool EnableFilters => true;

    protected override string StoreName => nameof(OpenEdgeTPTFiltersInheritanceBulkUpdatesFixture);
}
