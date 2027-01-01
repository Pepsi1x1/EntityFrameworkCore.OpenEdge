#nullable enable

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;

namespace EntityFrameworkCore.OpenEdge.Update.Internal
{
    /// <summary>
    /// Executes a single tracked write with positional ODBC parameters and checks the affected row count.
    /// </summary>
    public class OpenEdgeModificationCommandBatch : SingularModificationCommandBatch
    {
        private IRelationalCommand? _readback;
        private IRelationalCommand? _jsonRead;
        private IColumnModification[] _patches = [];
        private IReadOnlyList<IRelationalCommand> _deleteActions = [];

        /// <inheritdoc />
        public OpenEdgeModificationCommandBatch(ModificationCommandBatchFactoryDependencies dependencies)
            : base(dependencies)
        {
        }

        /// <inheritdoc />
        protected override void AddCommand(IReadOnlyModificationCommand modificationCommand)
        {
            OpenEdgeVersionParameter.PrepareWrites(modificationCommand);
            base.AddCommand(modificationCommand);
            if (modificationCommand.EntityState == EntityState.Deleted)
            {
                this._deleteActions = OpenEdgeDeleteActions.Create(
                    modificationCommand, base.Dependencies, base.RelationalCommandBuilder.Parameters);
                if (this._deleteActions.Count != 0)
                {
                    base.SetRequiresTransaction(true);
                }
            }
        }

        /// <inheritdoc />
        protected override void AddParameters(IReadOnlyModificationCommand modificationCommand)
        {
            if (modificationCommand.StoreStoredProcedure != null)
            {
                base.AddParameters(modificationCommand);
                return;
            }

            // A concurrency token can occur in both SET and WHERE. Its two values need separate
            // positions, and IS NULL predicates have no corresponding parameter.
            foreach (IColumnModification column in modificationCommand.ColumnModifications)
            {
                if (column.IsWrite && column.UseCurrentValueParameter)
                {
                    string name = column.ParameterName!;
                    if (column.IsRead && column.Property.IsOpenEdgeSaveChangesVersion())
                    {
                        string parameterName = base.Dependencies.SqlGenerationHelper.GenerateParameterName(name);
                        base.RelationalCommandBuilder.AddParameter(new OpenEdgeVersionParameter(name, parameterName, column.TypeMapping!));
                    }
                    else
                    {
                        this.BindValue(column, name, column.Value);
                    }
                }
            }

            foreach (IColumnModification column in modificationCommand.ColumnModifications)
            {
                if (!column.IsCondition || !column.UseParameter)
                {
                    continue;
                }

                bool original = column.UseOriginalValueParameter;
                object? value = original ? column.OriginalValue : column.Value;
                if (value != null)
                {
                    string name = original ? column.OriginalParameterName! : column.ParameterName!;
                    this.BindValue(column, name, value);
                }
            }

            if (base.ResultSetMappings[0] == ResultSetMapping.LastInResultSet)
            {
                this._readback = this.CreateKeyLookup(modificationCommand,
                    modificationCommand.ColumnModifications.Where(column => column.IsRead), forUpdate: false);
            }

            this._patches = modificationCommand.ColumnModifications
                .Where(column => column.IsWrite && column.JsonPath is { IsRoot: false }).ToArray();
            if (this._patches.Length != 0)
            {
                this._jsonRead = this.CreateKeyLookup(modificationCommand, this._patches, forUpdate: true);
            }
        }

        /// <inheritdoc />
        public override void Execute(IRelationalConnection connection)
        {
            if (this._deleteActions.Count != 0)
            {
                RelationalCommandParameterObject parameters = this.GetDeleteActionParameters(connection);
                try
                {
                    foreach (IRelationalCommand action in this._deleteActions)
                    {
                        action.ExecuteNonQuery(parameters);
                    }
                }
                catch (DbException error)
                {
                    throw this.DeleteActionError(error);
                }
            }

            if (this._jsonRead != null)
            {
                RelationalCommandParameterObject parameters = this.GetJsonReadParameters(connection);
                using RelationalDataReader reader = this._jsonRead.ExecuteReader(parameters);
                this.ApplyJsonPatches(reader, reader.Read());
            }

            base.Execute(connection);
        }

        /// <inheritdoc />
        public override async Task ExecuteAsync(IRelationalConnection connection, CancellationToken cancellationToken = default)
        {
            if (this._deleteActions.Count != 0)
            {
                RelationalCommandParameterObject parameters = this.GetDeleteActionParameters(connection);
                try
                {
                    foreach (IRelationalCommand action in this._deleteActions)
                    {
                        await action.ExecuteNonQueryAsync(parameters, cancellationToken).ConfigureAwait(false);
                    }
                }
                catch (DbException error)
                {
                    throw this.DeleteActionError(error);
                }
            }

            if (this._jsonRead != null)
            {
                RelationalCommandParameterObject parameters = this.GetJsonReadParameters(connection);
                await using RelationalDataReader reader = await this._jsonRead.ExecuteReaderAsync(parameters, cancellationToken)
                    .ConfigureAwait(false);
                bool found = await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                this.ApplyJsonPatches(reader, found);
            }

            await base.ExecuteAsync(connection, cancellationToken).ConfigureAwait(false);
        }

        private DbUpdateException DeleteActionError(DbException error)
            => new DbUpdateException("OpenEdge could not apply a dependent delete action.", error, base.ModificationCommands[0].Entries);

        private RelationalCommandParameterObject GetDeleteActionParameters(IRelationalConnection connection)
        {
            if (connection.CurrentTransaction == null)
            {
                throw new InvalidOperationException("A transaction is required to apply OpenEdge SaveChanges cascades.");
            }

            return this.GetReadbackParameters(connection);
        }

        private RelationalCommandParameterObject GetJsonReadParameters(IRelationalConnection connection)
        {
            if (connection.CurrentTransaction == null)
            {
                throw new InvalidOperationException("A transaction is required to update a path in an OpenEdge JSON document.");
            }

            return this.GetReadbackParameters(connection);
        }

        private void ApplyJsonPatches(RelationalDataReader reader, bool found)
        {
            if (!found)
            {
                throw new DbUpdateConcurrencyException(
                    "The row containing the JSON document no longer exists.", base.ModificationCommands[0].Entries);
            }

            for (int index = 0; index < this._patches.Length; index++)
            {
                IColumnModification patch = this._patches[index];
                if (reader.DbDataReader.IsDBNull(index) || !patch.UseCurrentValueParameter)
                {
                    throw new InvalidOperationException($"Cannot apply a partial JSON update to '{patch.ColumnName}'.");
                }

                string document = reader.DbDataReader.GetString(index);
                base.ParameterValues[patch.ParameterName] = OpenEdgeJsonPatch.Apply(
                    document, patch.JsonPath!, (string?)patch.Value);
            }
        }

        /// <inheritdoc />
        protected override void Consume(RelationalDataReader reader)
        {
            if (base.ModificationCommands[0].StoreStoredProcedure != null)
            {
                base.Consume(reader);
                return;
            }

            int affected = reader.DbDataReader.RecordsAffected;
            if (affected != 1)
            {
                base.ThrowAggregateUpdateConcurrencyException(reader, 1, 1, affected);
                return;
            }

            if (this._readback != null)
            {
                reader.Close();
                RelationalCommandParameterObject parameters = this.GetReadbackParameters(reader.RelationalConnection);
                using RelationalDataReader values = this._readback.ExecuteReader(parameters);
                base.ConsumeResultSet(0, values);
            }
        }

        /// <inheritdoc />
        protected override async Task ConsumeAsync(RelationalDataReader reader, CancellationToken cancellationToken = default)
        {
            if (base.ModificationCommands[0].StoreStoredProcedure != null)
            {
                await base.ConsumeAsync(reader, cancellationToken).ConfigureAwait(false);
                return;
            }

            int affected = reader.DbDataReader.RecordsAffected;
            if (affected != 1)
            {
                await base.ThrowAggregateUpdateConcurrencyExceptionAsync(reader, 1, 1, affected, cancellationToken)
                    .ConfigureAwait(false);
                return;
            }

            if (this._readback != null)
            {
                await reader.CloseAsync().ConfigureAwait(false);
                RelationalCommandParameterObject parameters = this.GetReadbackParameters(reader.RelationalConnection);
                await using RelationalDataReader values = await this._readback.ExecuteReaderAsync(parameters, cancellationToken)
                    .ConfigureAwait(false);
                await base.ConsumeResultSetAsync(0, values, cancellationToken).ConfigureAwait(false);
            }
        }

        private void BindValue(IColumnModification column, string name, object? value)
        {
            if (OpenEdgeUpdateSqlGenerator.RequiresEmptyBinaryLiteral(column, value))
            {
                return;
            }

            string parameterName = base.Dependencies.SqlGenerationHelper.GenerateParameterName(name);
            base.RelationalCommandBuilder.AddParameter(name, parameterName, column.TypeMapping!, column.IsNullable);
            base.ParameterValues[name] = value;
        }

        private IRelationalCommand CreateKeyLookup(
            IReadOnlyModificationCommand command, IEnumerable<IColumnModification> selected, bool forUpdate)
        {
            ISqlGenerationHelper helper = base.Dependencies.SqlGenerationHelper;
            IRelationalCommandBuilder builder = base.Dependencies.CommandBuilderFactory.Create();
            string[] columns = selected
                .Select(column => helper.DelimitIdentifier(column.ColumnName))
                .ToArray();
            string table = helper.DelimitIdentifier(command.TableName, command.Schema);
            string projection = string.Join(", ", columns);
            builder.Append($"SELECT {projection} FROM {table} WHERE ");

            string separator = string.Empty;
            foreach (IColumnModification key in command.ColumnModifications.Where(column => column.IsKey))
            {
                string column = helper.DelimitIdentifier(key.ColumnName);
                builder.Append($"{separator}{column} = ");
                separator = " AND ";

                if (key.IsRead)
                {
                    // Only a constant default identifies an omitted key before the write.
                    // Validate every key component while preparing the batch, before execution.
                    if (command.EntityState != EntityState.Added || key.IsWrite
                        || key.Column is not IColumn
                        {
                            DefaultValueSql: null, ComputedColumnSql: null, DefaultValue: not null and not DBNull
                        } generated)
                    {
                        throw UnknownGeneratedKey(command);
                    }

                    // IColumn already applied the property's converter.
                    builder.Append(key.TypeMapping!.GenerateProviderValueSqlLiteral(generated.DefaultValue));
                    continue;
                }

                object? value = key.UseOriginalValueParameter ? key.OriginalValue : key.Value;
                if (OpenEdgeUpdateSqlGenerator.RequiresEmptyBinaryLiteral(key, value))
                {
                    builder.Append(OpenEdgeUpdateSqlGenerator.EMPTY_BINARY);
                    continue;
                }

                string name = key.UseOriginalValueParameter ? key.OriginalParameterName! : key.ParameterName!;
                string parameterName = helper.GenerateParameterName(name);
                builder.Append("?");
                builder.AddParameter(name, parameterName, key.TypeMapping!, key.IsNullable);
            }

            if (separator.Length == 0)
            {
                throw forUpdate
                    ? new InvalidOperationException($"OpenEdge cannot locate a row of '{command.TableName}' without a key.")
                    : UnknownGeneratedKey(command);
            }

            if (forUpdate)
            {
                builder.Append(" FOR UPDATE");
            }

            return builder.Build();
        }

        private static NotSupportedException UnknownGeneratedKey(IReadOnlyModificationCommand command)
            => new NotSupportedException(
                $"OpenEdge cannot retrieve a generated key for '{command.TableName}'. Supply the key before saving.");

        private RelationalCommandParameterObject GetReadbackParameters(IRelationalConnection connection)
            => new RelationalCommandParameterObject(
                connection, base.ParameterValues, null, base.Dependencies.CurrentContext.Context,
                base.Dependencies.Logger, CommandSource.SaveChanges);
    }
}
