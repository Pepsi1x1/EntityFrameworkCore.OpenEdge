using EFCore.OpenEdge.SpecificationTests.ChangeTracking;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the DataAnnotation model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeDataAnnotationFixture : Microsoft.EntityFrameworkCore.DataAnnotationRelationalTestBase<OpenEdgeDataAnnotationFixture>.DataAnnotationRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        DataAnnotationOpenEdgeTest.ConfigureTimestamp(modelBuilder);
    }
}
