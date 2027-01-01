namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Enables the upstream country filter on the TPC inheritance BulkUpdates model.</summary>
public sealed class OpenEdgeTPCFiltersInheritanceBulkUpdatesFixture : OpenEdgeTPCInheritanceBulkUpdatesFixture
{
    /// <inheritdoc />
    public override bool EnableFilters => true;

    protected override string StoreName => nameof(OpenEdgeTPCFiltersInheritanceBulkUpdatesFixture);
}
