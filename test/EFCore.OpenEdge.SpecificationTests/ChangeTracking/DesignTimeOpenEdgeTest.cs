using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core DesignTime specifications on OpenEdge.</summary>
public sealed class DesignTimeOpenEdgeTest(OpenEdgeDesignTimeFixture fixture)
    : Microsoft.EntityFrameworkCore.DesignTimeTestBase<OpenEdgeDesignTimeFixture>(fixture)
{
    protected override System.Reflection.Assembly ProviderAssembly => typeof(EntityFrameworkCore.OpenEdge.Extensions.OpenEdgeServiceCollectionExtensions).Assembly;
}
