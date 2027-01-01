using System;
using System.Data.Common;
using System.Linq;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Limits the scoped design-time reader to the objects owned by the migration fixture.</summary>
internal sealed class OpenEdgeMigrationCatalog(
    IDatabaseModelFactory reader,
    Func<DatabaseModelFactoryOptions, DatabaseModelFactoryOptions> scope,
    OpenEdgeMigrationSequences? sequences = null)
    : IDatabaseModelFactory
{
    internal OpenEdgeMigrationCatalog(IDatabaseModelFactory reader, OpenEdgeMigrationObjects objects)
        : this(reader, objects.GetOptions, objects.Sequences)
    {
    }

    /// <inheritdoc />
    public DatabaseModel Create(string connectionString, DatabaseModelFactoryOptions options)
        => this.Read(options, selected => reader.Create(connectionString, selected));

    /// <inheritdoc />
    public DatabaseModel Create(DbConnection connection, DatabaseModelFactoryOptions options)
        => this.Read(options, selected => reader.Create(connection, selected));

    private DatabaseModel Read(DatabaseModelFactoryOptions options, Func<DatabaseModelFactoryOptions, DatabaseModel> read)
    {
        DatabaseModel model = read(scope(options));
        if (sequences is { HasObjects: true } && !options.Tables.Any() && !options.Schemas.Any())
        {
            // PUB is shared across all stores. Include only real catalog entries
            // for sequences this fixture created, without importing PUB tables.
            DatabaseModel shared = read(new DatabaseModelFactoryOptions(schemas: ["PUB"]));
            foreach (DatabaseSequence sequence in shared.Sequences)
            {
                if (sequences.ResolveName(sequence.Name) is string identifier)
                {
                    sequence.Database = model;
                    sequence.Name = identifier;
                    model.Sequences.Add(sequence);
                }
            }
        }

        return model;
    }
}
