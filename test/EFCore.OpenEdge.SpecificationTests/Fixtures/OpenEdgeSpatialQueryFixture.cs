using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.NetTopologySuite;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the SpatialQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeSpatialQueryFixture : Microsoft.EntityFrameworkCore.Query.SpatialQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override IServiceCollection AddServices(IServiceCollection serviceCollection)
        => base.AddServices(serviceCollection).AddEntityFrameworkOpenEdgeNetTopologySuite();
}
