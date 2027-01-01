using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Uses EF Core's function model, context and seed data on the OpenEdge test store.</summary>
public sealed class OpenEdgeUdfDbFunctionFixture : UdfDbFunctionTestBase<OpenEdgeUdfDbFunctionFixture>.UdfFixtureBase
{
    protected override string StoreName => nameof(OpenEdgeUdfDbFunctionFixture);

    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override async Task SeedAsync(DbContext context)
    {
        // UdfFixtureBase tracks the sample graph and leaves the write to each provider.
        await base.SeedAsync(context);
        await context.SaveChangesAsync();
    }
}
