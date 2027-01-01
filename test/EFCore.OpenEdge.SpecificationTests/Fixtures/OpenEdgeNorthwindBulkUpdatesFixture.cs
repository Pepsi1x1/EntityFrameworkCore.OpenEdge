using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the NorthwindBulkUpdates model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeNorthwindBulkUpdatesFixture : Microsoft.EntityFrameworkCore.BulkUpdates.NorthwindBulkUpdatesRelationalFixture<NoopModelCustomizer>
{
    /// <inheritdoc />
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override string StoreName => nameof(OpenEdgeNorthwindBulkUpdatesFixture);

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);

        // The bulk tests use the original Northwind identifier in raw SQL.
        // Keep the generated DML and the raw subquery on the same physical rows.
        modelBuilder.Entity<OrderDetail>().ToTable("Order Details");
    }
}
