using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the PrimitiveCollectionsQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgePrimitiveCollectionsQueryFixture : Microsoft.EntityFrameworkCore.Query.PrimitiveCollectionsQueryTestBase<OpenEdgePrimitiveCollectionsQueryFixture>.PrimitiveCollectionsQueryFixtureBase, ITestSqlLoggerFactory
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.OpenOnDemand;

    /// <inheritdoc />
    public TestSqlLoggerFactory TestSqlLoggerFactory => (TestSqlLoggerFactory)base.ListLoggerFactory;

    /// <inheritdoc />
    public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => OpenEdgeJsonStorage.AddLookup(base.AddOptions(builder));

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeJsonStorage.ConfigurePrimitiveCollections(modelBuilder);
    }
}
