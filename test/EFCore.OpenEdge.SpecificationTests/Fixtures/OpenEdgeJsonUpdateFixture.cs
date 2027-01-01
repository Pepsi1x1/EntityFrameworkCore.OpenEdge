using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the JsonUpdate model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeJsonUpdateFixture : Microsoft.EntityFrameworkCore.Update.JsonUpdateFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeNestedCollections.Configure(modelBuilder);
    }
}
