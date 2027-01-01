using System;
using System.Data;
using System.Data.Odbc;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Creates the provider-specific migration test store.</summary>
public sealed class OpenEdgeMigrationsFixture : MigrationsTestBase<OpenEdgeMigrationsFixture>.MigrationsFixtureBase
{
    private readonly OpenEdgeMigrationSequences sequences = new OpenEdgeMigrationSequences();

    /// <inheritdoc />
    public override RelationalTestHelpers TestHelpers => OpenEdgeTestHelpers.Migrations;

    protected override string StoreName => nameof(OpenEdgeMigrationsFixture);
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => base.AddOptions(builder).AddInterceptors(this.sequences);

    /// <inheritdoc />
    protected override async Task CleanAsync(DbContext context)
    {
        await base.CleanAsync(context);

        // EF invokes this callback before the store resets its schema. Open
        // the shared connection here so cleanup will not close it and leave
        // an idle ODBC session while the next connection performs DDL.
        RelationalTestStore store = (RelationalTestStore)base.TestStore;
        if (store.ConnectionState != ConnectionState.Open)
        {
            OdbcConnection.ReleaseObjectPool();
            await store.OpenConnectionAsync();
        }
    }

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        try
        {
            // Normally EF cleans in a finally block after each migration. Retain
            // ownership until cleanup has committed if a test exits early.
            if (this.sequences.HasObjects)
            {
                await using DbContext context = base.CreateContext();
                await base.TestStore.CleanAsync(context, createTables: false);
            }
        }
        finally
        {
            await base.DisposeAsync();
        }
    }

    protected override IServiceCollection AddServices(IServiceCollection services)
    {
        // The migration tests reverse engineer their DDL using the context's services.
        // Application contexts normally resolve the catalog reader only at design time.
        ServiceCollection designServices = new ServiceCollection();
        Type readerType = OpenEdgeRuntimeDesignTimeServices.RegisterProvider(designServices);

        return base.AddServices(services)
            .AddSingleton(this.sequences)
            .AddSingleton<OpenEdgeMigrationObjects>()
            .AddSingleton<IOpenEdgeStoreCleanup>(provider => provider.GetRequiredService<OpenEdgeMigrationObjects>())
            .AddScoped(readerType)
            .AddScoped<IDatabaseModelFactory>(provider => new OpenEdgeMigrationCatalog(
                (IDatabaseModelFactory)provider.GetRequiredService(readerType),
                provider.GetRequiredService<OpenEdgeMigrationObjects>()));
    }
}
