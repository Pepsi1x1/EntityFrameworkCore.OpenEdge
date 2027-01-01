using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestModels.JsonQuery;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Uses bounded JSON columns and a lookup function in the fixture's isolated schema.</summary>
public sealed class OpenEdgeJsonQueryFixture : JsonQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.OpenOnDemand;

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeNestedCollections.Configure(modelBuilder);
        OpenEdgeJsonStorage.Configure(modelBuilder);
    }

    protected override async Task SeedAsync(JsonQueryContext context)
    {
        await OpenEdgeJsonStorage.InstallAsync(context);
        await base.SeedAsync(context);
    }
}
