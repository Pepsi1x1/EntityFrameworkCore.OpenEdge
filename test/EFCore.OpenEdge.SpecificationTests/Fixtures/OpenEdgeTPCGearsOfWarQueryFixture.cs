using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPCGearsOfWarQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPCGearsOfWarQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCGearsOfWarQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeGearsOfWarModel.ConfigureTemporalProperties(modelBuilder);
    }
}
