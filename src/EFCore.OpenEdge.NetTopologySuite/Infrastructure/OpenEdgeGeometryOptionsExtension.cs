using System;
using System.Collections.Generic;
using System.Linq;
using EntityFrameworkCore.OpenEdge.NetTopologySuite.Storage;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace EntityFrameworkCore.OpenEdge.NetTopologySuite.Infrastructure;

internal sealed class OpenEdgeGeometryOptionsExtension : IDbContextOptionsExtension
{
    internal OpenEdgeGeometryOptionsExtension()
    {
        this.Info = new OpenEdgeGeometryOptionsInfo(this);
    }

    public DbContextOptionsExtensionInfo Info { get; }

    public void ApplyServices(IServiceCollection services)
        => services.AddEntityFrameworkOpenEdgeNetTopologySuite();

    public void Validate(IDbContextOptions options)
    {
        IServiceProvider? provider = options.FindExtension<CoreOptionsExtension>()?.InternalServiceProvider;
        if (provider != null)
        {
            IEnumerable<IRelationalTypeMappingSourcePlugin> plugins = provider.GetServices<IRelationalTypeMappingSourcePlugin>();
            if (!plugins.OfType<OpenEdgeGeometryMappingPlugin>().Any())
            {
                throw new InvalidOperationException(
                    "Register AddEntityFrameworkOpenEdgeNetTopologySuite() on the internal service provider.");
            }
        }
    }
}
