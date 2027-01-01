using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ProxyGraphUpdates model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeProxyGraphUpdatesFixture : Microsoft.EntityFrameworkCore.ProxyGraphUpdatesTestBase<OpenEdgeProxyGraphUpdatesFixture>.ProxyGraphUpdatesFixtureBase
{
    protected override string StoreName => nameof(OpenEdgeProxyGraphUpdatesFixture);

    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => base.AddOptions(builder).UseLazyLoadingProxies().UseChangeTrackingProxies();

    /// <inheritdoc />
    protected override IServiceCollection AddServices(IServiceCollection services)
        => base.AddServices(services).AddEntityFrameworkProxies();

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        OpenEdgeGraphDeleteActions.Configure(modelBuilder, clientCascade: false);
    }
}
