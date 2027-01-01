using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.NetTopologySuite;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the Spatial model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeSpatialFixture : Microsoft.EntityFrameworkCore.SpatialFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override IServiceCollection AddServices(IServiceCollection serviceCollection)
        => base.AddServices(serviceCollection).AddEntityFrameworkOpenEdgeNetTopologySuite();
}
