using System;
using System.Data.Odbc;
using System.Linq;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Scaffolding;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Tracks the explicitly named tables in EF's migration tests outside the fixture owner.</summary>
internal sealed class OpenEdgeMigrationObjects(OpenEdgeMigrationSequences sequences) : IOpenEdgeStoreCleanup
{
    // dbo2.People can reference the generated schema's Employers table. It must go first.
    private static readonly (string Owner, string Table)[] Tables =
    [
        ("dbo2", "People"),
        ("SomeOtherSchema", "People"),
        ("MySchema", "Entity"),
        ("TestTableSchema", "TestTable")
    ];

    private DatabaseModelFactoryOptions? scope;

    internal OpenEdgeMigrationSequences Sequences => sequences;

    internal DatabaseModelFactoryOptions GetOptions(DatabaseModelFactoryOptions options)
    {
        // A shared test database contains unrelated fixture schemas. EF's migration
        // assertions expect the catalog of just this store when no filter is supplied.
        if (options.Tables.Any() || options.Schemas.Any())
        {
            return options;
        }

        return this.scope ?? throw new InvalidOperationException("The migration store has not been initialized.");
    }

    /// <inheritdoc />
    public void Reset(OdbcConnection connection, string schema)
    {
        OpenEdgeTestDatabase.CheckCatalog(connection);
        sequences.Reset(connection);
        foreach ((string owner, string table) in Tables)
        {
            using OdbcCommand lookup = connection.CreateCommand();
            lookup.CommandText = "SELECT 1 FROM SYSPROGRESS.SYSTABLES WHERE owner = ? AND tbl = ?";
            lookup.Parameters.Add("owner", OdbcType.VarChar, 32).Value = owner;
            lookup.Parameters.Add("table", OdbcType.VarChar, 32).Value = table;
            if (lookup.ExecuteScalar() == null)
            {
                continue;
            }

            if (this.scope == null)
            {
                throw new InvalidOperationException($"The migration fixture requires a fresh database. Found {owner}.{table}.");
            }

            using OdbcCommand drop = connection.CreateCommand();
            drop.CommandText = $"DROP TABLE \"{owner}\".\"{table}\"";
            drop.ExecuteNonQuery();
        }

        this.scope ??= new DatabaseModelFactoryOptions(
            Tables.Select(item => $"{item.Owner}.{item.Table}"), [schema]);
    }
}
