using System;
using EntityFrameworkCore.OpenEdge.NetTopologySuite.Infrastructure;
using EntityFrameworkCore.OpenEdge.NetTopologySuite.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EntityFrameworkCore.OpenEdge.NetTopologySuite;

/// <summary>Registers NetTopologySuite geometry storage and JSON serialization for OpenEdge.</summary>
public static class OpenEdgeNetTopologySuiteExtensions
{
    /// <summary>Enables geometry properties on an OpenEdge context without installing spatial SQL translators.</summary>
    public static TBuilder UseOpenEdgeNetTopologySuite<TBuilder>(this TBuilder optionsBuilder)
        where TBuilder : DbContextOptionsBuilder
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        IDbContextOptionsBuilderInfrastructure infrastructure = optionsBuilder;
        OpenEdgeGeometryOptionsExtension extension = new OpenEdgeGeometryOptionsExtension();
        infrastructure.AddOrUpdateExtension(extension);
        return optionsBuilder;
    }

    /// <summary>Adds the geometry mapping to an externally managed EF internal service provider.</summary>
    public static IServiceCollection AddEntityFrameworkOpenEdgeNetTopologySuite(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        ServiceDescriptor plugin = ServiceDescriptor.Singleton<IRelationalTypeMappingSourcePlugin, OpenEdgeGeometryMappingPlugin>();
        services.TryAddEnumerable(plugin);
        return services;
    }
}
