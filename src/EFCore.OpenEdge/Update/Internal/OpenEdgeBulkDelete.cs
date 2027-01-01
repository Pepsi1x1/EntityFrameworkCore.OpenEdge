#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Update.Internal;

/// <summary>Locks a bounded principal key set before dependent writes can change the original predicate.</summary>
internal sealed class OpenEdgeBulkDelete(
    ITable table,
    string key,
    IRelationalCommandTemplate capture,
    ISqlGenerationHelper sql,
    IRelationalCommandBuilderFactory factory,
    RelationalTypeMapping mapping)
{
    // One parameter per key, reused in each statement. Splitting the set could delete a
    // principal in one chunk before its dependent in another.
    private const int MAX_KEYS = 256;

    internal static IColumn? GetKey(ITable target)
    {
        bool enabled = target.ReferencingForeignKeyConstraints.SelectMany(constraint => constraint.MappedForeignKeys)
            .Any(foreignKey => foreignKey.HasOpenEdgeBulkDeleteCascade());
        if (!enabled)
        {
            return null;
        }

        if (target.PrimaryKey?.Columns is not [IColumn column] || column.ProviderClrType != typeof(int)
            || !(column.StoreType.Equals("integer", StringComparison.OrdinalIgnoreCase)
                || column.StoreType.Equals("int", StringComparison.OrdinalIgnoreCase)))
        {
            throw new NotSupportedException("OpenEdge bulk delete cascades require a single INTEGER primary key.");
        }

        return column;
    }

    internal int Execute(RelationalCommandParameterObject parameters)
    {
        IRelationalConnection connection = parameters.Connection;
        using IDbContextTransaction? transaction = NeedsTransaction(connection)
            ? connection.BeginTransaction(System.Data.IsolationLevel.Serializable)
            : null;
        try
        {
            IRelationalCommand selection = this.CreateSelection();
            List<int> keys = ReadKeys(selection, parameters);
            int count = 0;
            if (keys.Count != 0)
            {
                IReadOnlyList<IRelationalCommand> commands = this.BuildWrites(
                    keys, out IReadOnlyDictionary<string, object?> values, out IRelationalCommand locking);
                RelationalCommandParameterObject writes = WriteParameters(parameters, values);
                List<int> locked = ReadKeys(locking, writes);
                VerifyKeys(keys, locked);
                List<int> matched = ReadKeys(selection, parameters);
                VerifyKeys(keys, matched);
                foreach (IRelationalCommand command in commands)
                {
                    count = command.ExecuteNonQuery(writes);
                }

                VerifyCount(keys.Count, count);
            }

            transaction?.Commit();
            return count;
        }
        catch
        {
            transaction?.Rollback();
            throw;
        }
    }

    internal async Task<int> ExecuteAsync(RelationalCommandParameterObject parameters, CancellationToken cancellationToken)
    {
        IRelationalConnection connection = parameters.Connection;
        await using IDbContextTransaction? transaction = NeedsTransaction(connection)
            ? await connection.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false)
            : null;
        try
        {
            IRelationalCommand selection = this.CreateSelection();
            List<int> keys = await ReadKeysAsync(selection, parameters, cancellationToken).ConfigureAwait(false);
            int count = 0;
            if (keys.Count != 0)
            {
                IReadOnlyList<IRelationalCommand> commands = this.BuildWrites(
                    keys, out IReadOnlyDictionary<string, object?> values, out IRelationalCommand locking);
                RelationalCommandParameterObject writes = WriteParameters(parameters, values);
                List<int> locked = await ReadKeysAsync(locking, writes, cancellationToken).ConfigureAwait(false);
                VerifyKeys(keys, locked);
                List<int> matched = await ReadKeysAsync(selection, parameters, cancellationToken).ConfigureAwait(false);
                VerifyKeys(keys, matched);
                foreach (IRelationalCommand command in commands)
                {
                    count = await command.ExecuteNonQueryAsync(writes, cancellationToken).ConfigureAwait(false);
                }

                VerifyCount(keys.Count, count);
            }

            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            return count;
        }
        catch
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            }

            throw;
        }
    }

    private IRelationalCommand CreateSelection()
    {
        // A cached query plan is shared across contexts. Each execution needs its own relational reader.
        IRelationalCommandBuilder builder = factory.Create();
        IRelationalCommand command = builder.Build();
        command.PopulateFrom(capture);
        return command;
    }

    private static bool NeedsTransaction(IRelationalConnection connection)
    {
        if (Transaction.Current != null || connection is ITransactionEnlistmentManager { EnlistedTransaction: not null })
        {
            throw new NotSupportedException("Use an explicit database transaction for OpenEdge bulk delete cascades.");
        }

        if (connection.CurrentTransaction is { } current)
        {
            if (current.GetDbTransaction().IsolationLevel == System.Data.IsolationLevel.ReadUncommitted)
            {
                throw new NotSupportedException("OpenEdge bulk delete cascades cannot use uncommitted reads.");
            }

            return false;
        }

        return true;
    }

    private static List<int> ReadKeys(IRelationalCommand command, RelationalCommandParameterObject parameters)
    {
        List<int> keys = [];
        using RelationalDataReader reader = command.ExecuteReader(parameters);
        while (reader.Read())
        {
            CaptureKey(reader, keys);
        }

        return keys;
    }

    private static async Task<List<int>> ReadKeysAsync(
        IRelationalCommand command, RelationalCommandParameterObject parameters, CancellationToken cancellationToken)
    {
        List<int> keys = [];
        await using RelationalDataReader reader = await command.ExecuteReaderAsync(parameters, cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            CaptureKey(reader, keys);
        }

        return keys;
    }

    private static void CaptureKey(RelationalDataReader reader, List<int> keys)
    {
        if (keys.Count == MAX_KEYS)
        {
            throw new InvalidOperationException($"OpenEdge bulk delete cascades support at most {MAX_KEYS} principal rows per call.");
        }

        int value = reader.DbDataReader.GetInt32(0);
        keys.Add(value);
    }

    private static void VerifyKeys(List<int> expected, List<int> actual)
    {
        HashSet<int> selected = expected.ToHashSet();
        if (selected.Count != expected.Count || actual.Count != selected.Count || !selected.SetEquals(actual))
        {
            throw new DbUpdateConcurrencyException("The set of principal keys changed while acquiring bulk delete locks.");
        }
    }

    private static void VerifyCount(int expected, int actual)
    {
        if (actual != expected)
        {
            throw new DbUpdateConcurrencyException($"OpenEdge locked {expected} principal rows but deleted {actual}.");
        }
    }

    private static RelationalCommandParameterObject WriteParameters(
        RelationalCommandParameterObject source, IReadOnlyDictionary<string, object?> values)
        => new RelationalCommandParameterObject(source.Connection, values, null, source.Context, source.Logger, source.CommandSource);

    private IReadOnlyList<IRelationalCommand> BuildWrites(
        IReadOnlyList<int> keys, out IReadOnlyDictionary<string, object?> values, out IRelationalCommand locking)
    {
        Dictionary<string, object?> bindings = new Dictionary<string, object?>(keys.Count);
        IRelationalCommandBuilder parent = factory.Create();
        string target = sql.DelimitIdentifier(table.Name, table.Schema);
        string name = sql.DelimitIdentifier(table.Name);
        string markers = string.Join(", ", Enumerable.Repeat("?", keys.Count));
        string predicate = $"{name}.{key} IN ({markers})";
        parent.Append($"DELETE FROM {target} WHERE {predicate}");
        for (int index = 0; index < keys.Count; index++)
        {
            string parameter = "key" + index.ToString(CultureInfo.InvariantCulture);
            string parameterName = sql.GenerateParameterName(parameter);
            parent.AddParameter(parameter, parameterName, mapping, nullable: false);
            bindings.Add(parameter, keys[index]);
        }

        values = bindings;
        // OpenEdge disallows FOR UPDATE on predicates with subqueries. Lock each selected
        // parent by its key, then evaluate the original predicate again before any write.
        IRelationalCommandBuilder lockBuilder = factory.Create();
        lockBuilder.Append($"SELECT {key} FROM {target} WHERE {predicate} FOR UPDATE");
        foreach (IRelationalParameter parameter in parent.Parameters)
        {
            lockBuilder.AddParameter(parameter);
        }

        locking = lockBuilder.Build();
        IReadOnlyList<IRelationalCommand> dependents = OpenEdgeDeleteActions.ForBulkDelete(
            table, predicate, sql, factory, parent.Parameters);
        return [.. dependents, parent.Build()];
    }
}
