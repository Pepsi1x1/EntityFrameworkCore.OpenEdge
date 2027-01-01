using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Uses the EF JSON query model with OpenEdge CLOB storage.</summary>
public sealed class OpenEdgeJsonQueryFixture : JsonQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeNestedCollections.Configure(modelBuilder);
    }
}
