using EFCore.OpenEdge.SpecificationTests.ChangeTracking;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the WithConstructors model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeWithConstructorsFixture : WithConstructorsTestBase<OpenEdgeWithConstructorsFixture>.WithConstructorsFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        WithConstructorsOpenEdgeTest.ConfigureBlogQuery(modelBuilder);
    }
}
