using System;
using System.Linq;
using System.Reflection;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Extensions;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

[assembly: DesignTimeProviderServices("EFCore.OpenEdge.SpecificationTests.Migrations.OpenEdgeRuntimeDesignTimeServices")]

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Limits runtime migration discovery to the fixture's share of the test database.</summary>
public sealed class OpenEdgeRuntimeDesignTimeServices : IDesignTimeServices
{
    /// <inheritdoc />
    public void ConfigureDesignTimeServices(IServiceCollection services)
    {
        Type readerType = RegisterProvider(services);
        services.AddScoped(readerType);
        services.Replace(ServiceDescriptor.Scoped<IDatabaseModelFactory>(provider =>
        {
            ICurrentDbContext current = provider.GetRequiredService<ICurrentDbContext>();
            string owner = OpenEdgeTestSchema.GetModelCacheKey(current.Context)
                ?? throw new InvalidOperationException("Runtime migrations require an isolated OpenEdge test schema.");
            IDatabaseModelFactory reader = (IDatabaseModelFactory)provider.GetRequiredService(readerType);
            return new OpenEdgeMigrationCatalog(reader, options =>
                options.Tables.Any() || options.Schemas.Any()
                    ? options
                    : new DatabaseModelFactoryOptions(schemas: [owner]));
        }));
    }

    internal static Type RegisterProvider(IServiceCollection designServices)
    {
        Assembly assembly = typeof(OpenEdgeServiceCollectionExtensions).Assembly;
        DesignTimeProviderServicesAttribute registration = assembly.GetCustomAttribute<DesignTimeProviderServicesAttribute>()
            ?? throw new InvalidOperationException("The OpenEdge provider does not declare its design-time services.");
        Type type = assembly.GetType(registration.TypeName, throwOnError: true)!;
        IDesignTimeServices design = (IDesignTimeServices)Activator.CreateInstance(type)!;
        design.ConfigureDesignTimeServices(designServices);
        return designServices.Last(service => service.ServiceType == typeof(IDatabaseModelFactory)).ImplementationType
            ?? throw new InvalidOperationException("The design services must register a database model factory type.");
    }
}
