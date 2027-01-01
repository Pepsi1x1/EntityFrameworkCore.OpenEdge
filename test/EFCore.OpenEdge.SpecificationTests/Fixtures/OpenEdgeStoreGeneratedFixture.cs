using EFCore.OpenEdge.SpecificationTests.ChangeTracking;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the StoreGenerated model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeStoreGeneratedFixture : StoreGeneratedTestBase<OpenEdgeStoreGeneratedFixture>.StoreGeneratedFixtureBase
{
    protected override string StoreName => nameof(OpenEdgeStoreGeneratedFixture);

    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        StoreGeneratedOpenEdgeTest.ConfigureStoreGeneration(modelBuilder);
    }
}
