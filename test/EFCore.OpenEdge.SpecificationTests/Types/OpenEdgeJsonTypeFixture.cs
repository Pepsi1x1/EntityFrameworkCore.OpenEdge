using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Types;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Runs EF's typed JSON tests with a bounded container and the standard scalar member mappings.</summary>
public abstract class OpenEdgeJsonTypeFixture<T> : RelationalTypeFixtureBase<T>
{
    /// <inheritdoc />
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => OpenEdgeJsonStorage.AddUpdates(base.AddOptions(builder));

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeJsonStorage.Configure(modelBuilder);
        OpenEdgeJsonStorage.ConfigurePrimitiveCollections(modelBuilder);
    }
}
