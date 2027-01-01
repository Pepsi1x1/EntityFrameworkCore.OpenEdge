using System;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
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
        Type readerType = OpenEdgeRuntimeDesignTimeServices.RegisterProvider(designServices);

        return base.AddServices(services)
            .AddSingleton<OpenEdgeMigrationObjects>()
            .AddSingleton<IOpenEdgeStoreCleanup>(provider => provider.GetRequiredService<OpenEdgeMigrationObjects>())
            .AddScoped(readerType)
            .AddScoped<IDatabaseModelFactory>(provider => new OpenEdgeMigrationCatalog(
                (IDatabaseModelFactory)provider.GetRequiredService(readerType),
                provider.GetRequiredService<OpenEdgeMigrationObjects>()));
    }
}
