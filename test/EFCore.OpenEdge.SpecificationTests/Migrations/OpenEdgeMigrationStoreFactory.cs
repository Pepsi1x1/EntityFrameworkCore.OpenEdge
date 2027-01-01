using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Shares the schema lifecycle between EF's regular and empty migration contexts.</summary>
internal sealed class OpenEdgeMigrationStoreFactory : RelationalTestStoreFactory
{
    /// <inheritdoc />
    public override TestStore Create(string storeName)
        => OpenEdgeTestStoreFactory.Instance.Create(storeName);

    /// <inheritdoc />
    public override TestStore GetOrCreate(string storeName)
        // Infrastructure contexts use a connection string, including parallel
        // migrations. Release the extra store session after initialization.
        => OpenEdgeTestStoreFactory.OpenOnDemand.GetOrCreate(storeName);

    /// <inheritdoc />
    public override IServiceCollection AddProviderServices(IServiceCollection serviceCollection)
        // EF builds a separate provider for the empty context directly through this factory.
        => OpenEdgeTestStoreFactory.Instance.AddProviderServices(serviceCollection)
            .Replace(ServiceDescriptor.Scoped<IRelationalDatabaseCreator, OpenEdgeMigrationDatabaseCreator>());
}
