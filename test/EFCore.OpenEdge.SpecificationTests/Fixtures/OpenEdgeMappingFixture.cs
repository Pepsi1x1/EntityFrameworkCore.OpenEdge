using EFCore.OpenEdge.SpecificationTests.Query;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Uses the fixture owner's schema when mapping entities.</summary>
public sealed class OpenEdgeMappingFixture : MappingQueryTestBase<OpenEdgeMappingFixture>.MappingQueryFixtureBase
{
    /// <inheritdoc />
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <summary>Isolates the two-column mapping model from the full Northwind tables regardless of fixture order.</summary>
    protected override string StoreName => nameof(OpenEdgeMappingFixture);

    /// <inheritdoc />
    protected override string DatabaseSchema => ((OpenEdgeTestStore)base.TestStore).SchemaName;

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        MappingQueryOpenEdgeTest.ConfigureMapping(modelBuilder, this.DatabaseSchema);
    }
}
