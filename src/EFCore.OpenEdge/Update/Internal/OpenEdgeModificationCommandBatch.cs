#nullable enable

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;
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

        /// <inheritdoc />
        public OpenEdgeModificationCommandBatch(ModificationCommandBatchFactoryDependencies dependencies)
            : base(dependencies)
        {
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
                    this.BindValue(column, column.ParameterName!, column.Value);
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
                this._readback = this.CreateReadback(modificationCommand);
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

        private IRelationalCommand CreateReadback(IReadOnlyModificationCommand command)
        {
            ISqlGenerationHelper helper = base.Dependencies.SqlGenerationHelper;
            IRelationalCommandBuilder builder = base.Dependencies.CommandBuilderFactory.Create();
            string[] columns = command.ColumnModifications
                .Where(column => column.IsRead)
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

            return builder.Build();
        }

        private RelationalCommandParameterObject GetReadbackParameters(IRelationalConnection connection)
            => new RelationalCommandParameterObject(
                connection, base.ParameterValues, null, base.Dependencies.CurrentContext.Context,
                base.Dependencies.Logger, CommandSource.SaveChanges);
    }
}
