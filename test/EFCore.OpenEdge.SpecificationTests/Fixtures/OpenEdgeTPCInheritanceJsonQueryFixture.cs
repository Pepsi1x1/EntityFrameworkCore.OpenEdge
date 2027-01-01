using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPCInheritanceJsonQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPCInheritanceJsonQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCInheritanceJsonQueryRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => OpenEdgeJsonStorage.AddLookup(base.AddOptions(builder));

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeTpcInheritanceModel.Configure(modelBuilder);
        OpenEdgeJsonStorage.Configure(modelBuilder);
    }
}
