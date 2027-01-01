using System;
using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Threading;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EFCore.OpenEdge.SpecificationTests.Scaffolding;

/// <summary>Tracks the one table EF's compiled model explicitly places outside its test store.</summary>
internal sealed class CompiledModelPrincipalTable : DbCommandInterceptor, IOpenEdgeStoreCleanup
{
    private const string TABLE = "\"mySchema\".\"PrincipalBase\"";
    private static readonly string[] PreflightQueries =
    [
        "SELECT 1 FROM SYSPROGRESS.SYSTABLES WHERE UPPER(owner) = 'MYSCHEMA'",
        "SELECT 1 FROM SYSPROGRESS.SYSPROCEDURES WHERE UPPER(owner) = 'MYSCHEMA'",
        "SELECT 1 FROM SYSPROGRESS.SYSSEQUENCES WHERE UPPER(\"seq-owner\") = 'MYSCHEMA'"
    ];

    private string? storeOwner;
    private OdbcConnection? storeConnection;
    private object? createdId;

    internal bool Created => this.createdId != null;

    /// <inheritdoc />
    public void Reset(OdbcConnection connection, string owner)
    {
        OpenEdgeTestDatabase.CheckCatalog(connection);
        if (this.storeOwner != null || !owner.StartsWith("EFSPEC_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The compiled model requires a dedicated specification store.");
        }

        // Check before EF starts DDL. Never adopt a pre-existing object, including a
        // table left by an interrupted run on a previously used test database.
        using OdbcCommand lookup = connection.CreateCommand();
        foreach (string query in PreflightQueries)
        {
            lookup.CommandText = query;
            if (lookup.ExecuteScalar() != null)
            {
                throw new InvalidOperationException("The compiled model requires an empty mySchema owner.");
            }
        }

        this.storeOwner = owner;
        this.storeConnection = connection;
    }

    /// <inheritdoc />
    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        if (command.CommandText.AsSpan().TrimStart().StartsWith("CREATE TABLE " + TABLE, StringComparison.Ordinal))
        {
            // Successful execution, rather than a catalog lookup alone, establishes ownership.
            OdbcConnection connection = (OdbcConnection)command.Connection!;
            OpenEdgeTestDatabase.CheckCatalog(connection);
            this.createdId = FindId(connection, (OdbcTransaction?)command.Transaction)
                ?? throw new InvalidOperationException("Cannot identify the newly created compiled model table.");
        }

        return result;
    }

    /// <inheritdoc />
    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        => ValueTask.FromResult(this.NonQueryExecuted(command, eventData, result));

    internal void Remove(OpenEdgeTestStore store)
    {
        if (!this.Created || this.storeOwner != store.SchemaName || this.storeConnection == null)
        {
            throw new InvalidOperationException("The compiled model table belongs to a different test store.");
        }

        OdbcConnection connection = this.storeConnection;
        bool openHere = connection.State != ConnectionState.Open;
        if (openHere)
        {
            store.OpenConnection();
        }

        try
        {
            OpenEdgeTestDatabase.CheckCatalog(connection);
            object? currentId = FindId(connection, null);
            if (currentId == null)
            {
                // Later DDL can fail and roll back the entire creation transaction.
                return;
            }

            if (!currentId.Equals(this.createdId))
            {
                throw new InvalidOperationException("The compiled model table changed ownership during the test.");
            }

            // The generated schema may contain foreign keys to the explicit principal.
            new OpenEdgeTestSchema(this.storeOwner).Reset(connection);
            using OdbcCommand drop = connection.CreateCommand();
            drop.CommandText = "DROP TABLE " + TABLE;
            drop.ExecuteNonQuery();
            this.createdId = null;
        }
        finally
        {
            if (openHere)
            {
                store.CloseConnection();
            }
        }
    }

    private static object? FindId(OdbcConnection connection, OdbcTransaction? transaction)
    {
        using OdbcCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT id FROM SYSPROGRESS.SYSTABLES WHERE owner = 'mySchema' AND tbl = 'PrincipalBase'";
        return command.ExecuteScalar();
    }
}
