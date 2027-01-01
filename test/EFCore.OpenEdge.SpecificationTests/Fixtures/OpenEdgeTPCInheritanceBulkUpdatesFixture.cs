using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPCInheritanceBulkUpdatesFixture model on the disposable OpenEdge test store.</summary>
public class OpenEdgeTPCInheritanceBulkUpdatesFixture : Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance.TPCInheritanceBulkUpdatesFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeTpcInheritanceModel.Configure(modelBuilder);
        OpenEdgeInheritanceBulkDeletes.Configure(modelBuilder);
    }
}
