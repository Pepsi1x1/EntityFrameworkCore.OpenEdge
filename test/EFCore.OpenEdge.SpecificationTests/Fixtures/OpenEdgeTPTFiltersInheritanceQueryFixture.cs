namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Enables the upstream country filter on the TPT inheritance Query model.</summary>
public sealed class OpenEdgeTPTFiltersInheritanceQueryFixture : OpenEdgeTPTInheritanceQueryFixture
{
    /// <inheritdoc />
    public override bool EnableFilters => true;

    protected override string StoreName => nameof(OpenEdgeTPTFiltersInheritanceQueryFixture);
}
