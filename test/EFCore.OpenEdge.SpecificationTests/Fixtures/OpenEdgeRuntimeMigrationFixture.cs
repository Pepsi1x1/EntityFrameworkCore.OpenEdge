using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the RuntimeMigration model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeRuntimeMigrationFixture : Microsoft.EntityFrameworkCore.RuntimeMigrationTestBase<OpenEdgeRuntimeMigrationFixture>.RuntimeMigrationFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
