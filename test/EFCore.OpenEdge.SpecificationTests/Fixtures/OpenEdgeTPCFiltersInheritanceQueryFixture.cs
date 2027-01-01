namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Enables the upstream country filter on the TPC inheritance Query model.</summary>
public sealed class OpenEdgeTPCFiltersInheritanceQueryFixture : OpenEdgeTPCInheritanceQueryFixture
{
    /// <inheritdoc />
    public override bool EnableFilters => true;

    protected override string StoreName => nameof(OpenEdgeTPCFiltersInheritanceQueryFixture);
}
