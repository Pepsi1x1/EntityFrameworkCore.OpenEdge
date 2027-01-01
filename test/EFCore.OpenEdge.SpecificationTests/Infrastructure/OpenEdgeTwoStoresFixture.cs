using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Provides distinct SQL stores for database switching tests.</summary>
public sealed class OpenEdgeTwoStoresFixture : ServiceProviderFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override object? GetAdditionalModelCacheKey(DbContext context)
        => OpenEdgeTestSchema.GetModelCacheKey(context);

    internal DbContextOptions CreateBackingOptions(string connectionString, OpenEdgeTestSchema schema)
    {
        DbContextOptionsBuilder builder = new DbContextOptionsBuilder().UseOpenEdge(connectionString, schema.Name)
            .AddInterceptors(schema);
        return base.AddOptions(builder).EnableDetailedErrors().UseInternalServiceProvider(base.ServiceProvider).Options;
    }
}
