using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Restricts the migration fixture to sequences it created in the shared PUB owner.</summary>
internal sealed partial class OpenEdgeMigrationSequences : DbCommandInterceptor
{
    private readonly Dictionary<string, (int Number, long Record)> created = new Dictionary<string, (int, long)>(
        StringComparer.OrdinalIgnoreCase);

    internal bool HasObjects => this.created.Count != 0;

    // SYSSEQUENCES folds even quoted names to uppercase. Resolve the spelling
    // only from this fixture's successful DDL for that same catalog identifier.
    internal string? ResolveName(string catalogName)
        => this.created.Keys.SingleOrDefault(name => string.Equals(name, catalogName, StringComparison.OrdinalIgnoreCase));

    /// <inheritdoc />
    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        this.CheckAccess(command);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(this.NonQueryExecuting(command, eventData, result));
    }

    /// <inheritdoc />
    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        Match match = SequenceDdl().Match(command.CommandText);
        if (match.Success && match.Groups[1].Value.Equals("CREATE", StringComparison.OrdinalIgnoreCase))
        {
            // The command has succeeded and its transaction is still open. A
            // collision or failed CREATE never registers a sequence for cleanup.
            string name = SequenceName(match);
            this.created[name] = ReadIdentity((OdbcTransaction)command.Transaction!, name)
                ?? throw new InvalidOperationException($"OpenEdge did not report the identity of PUB.{name}.");
        }

        return result;
    }

    /// <inheritdoc />
    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        => ValueTask.FromResult(this.NonQueryExecuted(command, eventData, result));

    internal void Reset(OdbcConnection connection)
    {
        if (!this.HasObjects)
        {
            return;
        }

        using OdbcTransaction transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        foreach (string name in this.created.Keys)
        {
            // A successful DROP or rolled-back CREATE leaves nothing to remove.
            if (ReadIdentity(transaction, name) is not { } identity)
            {
                continue;
            }

            this.RequireOwnership(name, identity);
            using OdbcCommand drop = connection.CreateCommand();
            drop.Transaction = transaction;
            string escaped = name.Replace("\"", "\"\"", StringComparison.Ordinal);
            drop.CommandText = $"DROP SEQUENCE \"PUB\".\"{escaped}\"";
            drop.ExecuteNonQuery();
        }

        transaction.Commit();
        this.created.Clear();
    }

    private void CheckAccess(DbCommand command)
    {
        Match match = SequenceDdl().Match(command.CommandText);
        if (!match.Success)
        {
            return;
        }

        if (command.Transaction is not OdbcTransaction transaction)
        {
            throw new InvalidOperationException("The migration fixture requires transactional sequence commands.");
        }

        OpenEdgeTestDatabase.CheckCatalog(transaction.Connection!);
        string name = SequenceName(match);
        (int Number, long Record)? identity = ReadIdentity(transaction, name);
        if (match.Groups[1].Value.Equals("CREATE", StringComparison.OrdinalIgnoreCase))
        {
            if (identity != null)
            {
                throw new InvalidOperationException($"The migration fixture cannot use existing sequence PUB.{name}.");
            }
        }
        else
        {
            this.RequireOwnership(name, identity);
        }
    }

    private void RequireOwnership(string name, (int Number, long Record)? identity)
    {
        if (!this.created.TryGetValue(name, out (int Number, long Record) expected) || identity != expected)
        {
            throw new InvalidOperationException($"The migration fixture does not own the current sequence PUB.{name}.");
        }
    }

    private static (int Number, long Record)? ReadIdentity(OdbcTransaction transaction, string name)
    {
        using OdbcCommand command = transaction.Connection!.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT "seq-num", "db-recid" FROM SYSPROGRESS.SYSSEQUENCES
            WHERE "seq-owner" = 'PUB' AND UPPER("seq-name") = UPPER(?)
            """;
        command.Parameters.Add("name", OdbcType.VarChar, 32).Value = name;
        using OdbcDataReader reader = command.ExecuteReader();
        return reader.Read() ? (reader.GetInt32(0), reader.GetInt64(1)) : null;
    }

    private static string SequenceName(Match match)
        => match.Groups[2].Value.Replace("\"\"", "\"", StringComparison.Ordinal);

    [GeneratedRegex("""^\s*(CREATE|ALTER|DROP) SEQUENCE "PUB"\."((?:""|[^"])+)"(?=\s|$)""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SequenceDdl();
}
