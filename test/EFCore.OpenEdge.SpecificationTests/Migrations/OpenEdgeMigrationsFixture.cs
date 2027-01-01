using System;
using System.Linq;
using System.Reflection;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Extensions;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Creates the provider-specific migration test store.</summary>
public sealed class OpenEdgeMigrationsFixture : MigrationsTestBase<OpenEdgeMigrationsFixture>.MigrationsFixtureBase
{
    /// <inheritdoc />
    public override RelationalTestHelpers TestHelpers => OpenEdgeTestHelpers.Instance;

    protected override string StoreName => nameof(OpenEdgeMigrationsFixture);
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override IServiceCollection AddServices(IServiceCollection services)
    {
        // The migration tests reverse engineer their DDL using the context's services.
        // Application contexts normally resolve the catalog reader only at design time.
        ServiceCollection designServices = new ServiceCollection();
        Assembly assembly = typeof(OpenEdgeServiceCollectionExtensions).Assembly;
        DesignTimeProviderServicesAttribute registration = assembly.GetCustomAttribute<DesignTimeProviderServicesAttribute>()
            ?? throw new InvalidOperationException("The OpenEdge provider does not declare its design-time services.");
        Type type = assembly.GetType(registration.TypeName, throwOnError: true)!;
        IDesignTimeServices design = (IDesignTimeServices)Activator.CreateInstance(type)!;
        design.ConfigureDesignTimeServices(designServices);
        Type readerType = designServices.Single(service => service.ServiceType == typeof(IDatabaseModelFactory)).ImplementationType
            ?? throw new InvalidOperationException("The design services must register a database model factory type.");

        return base.AddServices(services)
            .AddSingleton<OpenEdgeMigrationObjects>()
            .AddSingleton<IOpenEdgeStoreCleanup>(provider => provider.GetRequiredService<OpenEdgeMigrationObjects>())
            .AddScoped(readerType)
            .AddScoped<IDatabaseModelFactory>(provider => new OpenEdgeMigrationCatalog(
                (IDatabaseModelFactory)provider.GetRequiredService(readerType),
                provider.GetRequiredService<OpenEdgeMigrationObjects>()));
    }
}
