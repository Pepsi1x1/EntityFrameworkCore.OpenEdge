namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Enables the upstream country filter on the TPH inheritance Query model.</summary>
public sealed class OpenEdgeTPHFiltersInheritanceQueryFixture : OpenEdgeTPHInheritanceQueryFixture
{
    /// <inheritdoc />
    public override bool EnableFilters => true;

    protected override string StoreName => nameof(OpenEdgeTPHFiltersInheritanceQueryFixture);
}
