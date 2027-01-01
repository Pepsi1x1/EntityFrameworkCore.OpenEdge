namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Enables the upstream country filter on the TPH inheritance BulkUpdates model.</summary>
public sealed class OpenEdgeTPHFiltersInheritanceBulkUpdatesFixture : OpenEdgeTPHInheritanceBulkUpdatesFixture
{
    /// <inheritdoc />
    public override bool EnableFilters => true;

    protected override string StoreName => nameof(OpenEdgeTPHFiltersInheritanceBulkUpdatesFixture);
}
