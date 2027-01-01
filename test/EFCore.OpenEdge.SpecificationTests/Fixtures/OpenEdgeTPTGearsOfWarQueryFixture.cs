using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPTGearsOfWarQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPTGearsOfWarQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTGearsOfWarQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeGearsOfWarModel.ConfigureTemporalProperties(modelBuilder);
    }
}
