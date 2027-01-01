using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core RuntimeMigration specifications on OpenEdge.</summary>
public sealed class RuntimeMigrationOpenEdgeTest(OpenEdgeRuntimeMigrationFixture fixture)
    : Microsoft.EntityFrameworkCore.RuntimeMigrationTestBase<OpenEdgeRuntimeMigrationFixture>(fixture)
{
    protected override System.Reflection.Assembly ProviderAssembly => typeof(EntityFrameworkCore.OpenEdge.Extensions.OpenEdgeServiceCollectionExtensions).Assembly;
}
