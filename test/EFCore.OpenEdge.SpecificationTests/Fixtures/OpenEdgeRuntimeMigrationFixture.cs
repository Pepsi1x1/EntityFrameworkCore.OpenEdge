using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

// The generated snapshot imports the context's namespace and references
// RuntimeMigrationTestBase<OpenEdgeRuntimeMigrationFixture>.RuntimeMigrationDbContext.
// The generic argument must also resolve through that import.
namespace Microsoft.EntityFrameworkCore;

/// <summary>Provides the RuntimeMigration model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeRuntimeMigrationFixture : RuntimeMigrationTestBase<OpenEdgeRuntimeMigrationFixture>.RuntimeMigrationFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
