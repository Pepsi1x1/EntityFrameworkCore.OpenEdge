using System.Data.Common;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Limits the scoped design-time reader to the objects owned by the migration fixture.</summary>
internal sealed class OpenEdgeMigrationCatalog(IDatabaseModelFactory reader, OpenEdgeMigrationObjects objects)
    : IDatabaseModelFactory
{
    /// <inheritdoc />
    public DatabaseModel Create(string connectionString, DatabaseModelFactoryOptions options)
        => reader.Create(connectionString, objects.GetOptions(options));

    /// <inheritdoc />
    public DatabaseModel Create(DbConnection connection, DatabaseModelFactoryOptions options)
        => reader.Create(connection, objects.GetOptions(options));
}
