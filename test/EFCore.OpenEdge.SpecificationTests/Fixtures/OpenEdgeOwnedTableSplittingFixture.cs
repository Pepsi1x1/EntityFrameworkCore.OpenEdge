using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the OwnedTableSplitting model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeOwnedTableSplittingFixture : Microsoft.EntityFrameworkCore.Query.Associations.OwnedTableSplitting.OwnedTableSplittingRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        // The explicit upstream table name is 34 characters. OpenEdge permits at most 32.
        foreach (IMutableEntityType entity in modelBuilder.Model.GetEntityTypes())
        {
            if (entity.GetTableName() == "RelatedCollection_NestedCollection")
            {
                entity.SetTableName("RelatedCollection_Nested");
            }
        }
    }
}
