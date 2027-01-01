using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Provides the OpenEdge store for the relational migration infrastructure tests.</summary>
public sealed class OpenEdgeMigrationsInfrastructureFixture : MigrationsInfrastructureFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
