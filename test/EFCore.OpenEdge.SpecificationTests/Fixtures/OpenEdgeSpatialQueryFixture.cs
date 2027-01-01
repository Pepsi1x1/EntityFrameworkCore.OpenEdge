using System;
using System.Linq;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.NetTopologySuite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;
using NetTopologySuite.Geometries;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the SpatialQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeSpatialQueryFixture : Microsoft.EntityFrameworkCore.Query.SpatialQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override IServiceCollection AddServices(IServiceCollection serviceCollection)
        => base.AddServices(serviceCollection).AddEntityFrameworkOpenEdgeNetTopologySuite();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        // These fixtures use small geometries. OpenEdge cannot project BLOBs from derived tables.
        foreach (IMutableProperty property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            Type providerType = property.GetValueConverter()?.ProviderClrType ?? property.ClrType;
            if (typeof(Geometry).IsAssignableFrom(providerType))
            {
                property.SetColumnType("varbinary(4096)");
            }
        }
    }
}
