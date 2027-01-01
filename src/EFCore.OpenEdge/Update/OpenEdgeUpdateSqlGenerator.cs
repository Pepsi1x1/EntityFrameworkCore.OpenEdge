#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;

namespace EntityFrameworkCore.OpenEdge.Update
{
    /// <summary>
    /// Generates single OpenEdge statements. The batch checks the ODBC row count and reads
    /// generated columns in a separate query because OpenEdge has no RETURNING clause.
    /// </summary>
    public class OpenEdgeUpdateSqlGenerator : UpdateSqlGenerator
    {
        /// <inheritdoc />
        public OpenEdgeUpdateSqlGenerator(UpdateSqlGeneratorDependencies dependencies) : base(dependencies)
        {
        }

        /// <inheritdoc />
        public override ResultSetMapping AppendStoredProcedureCall(
            StringBuilder commandStringBuilder,
            IReadOnlyModificationCommand command,
            int commandPosition,
            out bool requiresTransaction)
        {
            // OpenEdge CALL binds positional IN, OUT and INOUT parameters. A function
            // return marker has no matching position in a procedure's parameter list.
            if (command.StoreStoredProcedure?.ReturnValue != null)
            {
                throw new NotSupportedException(
                    "OpenEdge procedures cannot return a function value. Map rows affected to an output parameter or result column.");
            }

            return base.AppendStoredProcedureCall(commandStringBuilder, command, commandPosition, out requiresTransaction);
        }

        /// <inheritdoc />
        public override ResultSetMapping AppendInsertOperation(
            StringBuilder commandStringBuilder,
            IReadOnlyModificationCommand command,
            int commandPosition,
            out bool requiresTransaction)
        {
            IReadOnlyList<IColumnModification> writes = GetWrites(command);
            base.AppendInsertCommand(commandStringBuilder, command.TableName, command.Schema, writes, []);
            return GetReadbackMapping(command, out requiresTransaction);
        }

        /// <inheritdoc />
        public override ResultSetMapping AppendUpdateOperation(
            StringBuilder commandStringBuilder,
            IReadOnlyModificationCommand command,
            int commandPosition,
            out bool requiresTransaction)
        {
            IReadOnlyList<IColumnModification> writes = GetWrites(command);
            IReadOnlyList<IColumnModification> conditions = GetConditions(command);
            base.AppendUpdateCommand(commandStringBuilder, command.TableName, command.Schema, writes, [], conditions);
            ResultSetMapping mapping = GetReadbackMapping(command, out requiresTransaction);
            // Keep the row locked from the initial JSON read until the UPDATE completes.
            requiresTransaction |= writes.Any(column => column.JsonPath is { IsRoot: false });
            return mapping;
        }

        /// <inheritdoc />
        public override ResultSetMapping AppendDeleteOperation(
            StringBuilder commandStringBuilder,
            IReadOnlyModificationCommand command,
            int commandPosition,
            out bool requiresTransaction)
        {
            IReadOnlyList<IColumnModification> conditions = GetConditions(command);
            base.AppendDeleteCommand(commandStringBuilder, command.TableName, command.Schema, [], conditions);
            requiresTransaction = false;
            return ResultSetMapping.NoResults;
        }

        internal string GetDeletePredicate(IReadOnlyModificationCommand command)
        {
            StringBuilder predicate = new StringBuilder();
            string separator = string.Empty;
            foreach (IColumnModification condition in GetConditions(command))
            {
                predicate.Append(separator);
                this.AppendWhereCondition(predicate, condition, condition.UseOriginalValueParameter);
                separator = " AND ";
            }

            return predicate.ToString();
        }

        /// <inheritdoc />
        public override void AppendObtainNextSequenceValueOperation(StringBuilder commandStringBuilder, string name, string? schema)
        {
            base.SqlGenerationHelper.DelimitIdentifier(commandStringBuilder, name, schema);
            commandStringBuilder.Append(".NEXTVAL");
        }

        /// <inheritdoc />
        public override void AppendNextSequenceValueOperation(StringBuilder commandStringBuilder, string name, string? schema)
        {
            base.AppendNextSequenceValueOperation(commandStringBuilder, name, schema);
            commandStringBuilder.Append(" FROM SYSPROGRESS.SYSCALCTABLE");
        }

        // DataDirect binds a zero-length VARBINARY as a single zero byte. Use a literal only
        // for this case, including when an EF converter produces an empty byte array.
        internal const string EMPTY_BINARY = "x''";

        internal static bool RequiresEmptyBinaryLiteral(IColumnModification column, object? value)
        {
            if (column.TypeMapping is not OpenEdgeBinaryTypeMapping binary
                || !binary.StoreTypeNameBase.Equals("varbinary", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            object? bytes = binary.Converter == null ? value : binary.Converter.ConvertToProvider(value);
            return bytes is byte[] { Length: 0 };
        }

        /// <inheritdoc />
        protected override void AppendValues(
            StringBuilder commandStringBuilder, string name, string? schema, IReadOnlyList<IColumnModification> operations)
        {
            if (operations.Count == 0)
            {
                return;
            }

            commandStringBuilder.Append('(');
            string separator = string.Empty;
            foreach (IColumnModification column in operations)
            {
                commandStringBuilder.Append(separator);
                if (column.IsWrite)
                {
                    this.AppendUpdateColumnValue(base.SqlGenerationHelper, column, commandStringBuilder, name, schema);
                }
                else
                {
                    commandStringBuilder.Append("DEFAULT");
                }

                separator = ", ";
            }

            commandStringBuilder.Append(')');
        }

        /// <inheritdoc />
        protected override void AppendUpdateColumnValue(
            ISqlGenerationHelper helper, IColumnModification column, StringBuilder builder, string name, string? schema)
        {
            if (column.UseCurrentValueParameter && RequiresEmptyBinaryLiteral(column, column.Value))
            {
                builder.Append(EMPTY_BINARY);
                return;
            }

            base.AppendUpdateColumnValue(helper, column, builder, name, schema);
        }

        /// <inheritdoc />
        protected override void AppendWhereCondition(
            StringBuilder builder, IColumnModification column, bool useOriginalValue)
        {
            object? value = useOriginalValue ? column.OriginalValue : column.Value;
            if (value != null)
            {
                OpenEdgeLargeObject.EnsureComparable(column.TypeMapping);
            }

            if (column.UseParameter && RequiresEmptyBinaryLiteral(column, value))
            {
                base.SqlGenerationHelper.DelimitIdentifier(builder, column.ColumnName);
                builder.Append(" = ").Append(EMPTY_BINARY);
                return;
            }

            base.AppendWhereCondition(builder, column, useOriginalValue);
        }

        private static IReadOnlyList<IColumnModification> GetWrites(IReadOnlyModificationCommand command)
        {
            IColumnModification[] writes = command.ColumnModifications.Where(column => column.IsWrite).ToArray();
            if (writes.Any(column => column.ColumnName.Equals("rowid", StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException("OpenEdge ROWID is read-only. Configure the property as store-generated.");
            }

            return writes;
        }

        private static IReadOnlyList<IColumnModification> GetConditions(IReadOnlyModificationCommand command)
        {
            IColumnModification[] conditions = command.ColumnModifications.Where(column => column.IsCondition).ToArray();
            if (conditions.Length == 0)
            {
                throw new InvalidOperationException("A tracked OpenEdge update or delete requires a row identifier.");
            }

            return conditions;
        }

        private static ResultSetMapping GetReadbackMapping(IReadOnlyModificationCommand command, out bool requiresTransaction)
        {
            requiresTransaction = command.ColumnModifications.Any(column => column.IsRead);
            if (!requiresTransaction)
            {
                return ResultSetMapping.NoResults;
            }

            // A literal column default is known before INSERT. SQL defaults, computed
            // values and keys generated on UPDATE cannot identify the written row.
            if (!command.ColumnModifications.Any(column => column.IsKey)
                || command.ColumnModifications.Any(column => column.IsKey && column.IsRead
                    && (command.EntityState != EntityState.Added || column.IsWrite
                        || column.Column is not IColumn
                        {
                            DefaultValueSql: null, ComputedColumnSql: null, DefaultValue: not null and not DBNull
                        })))
            {
                throw new NotSupportedException(
                    $"OpenEdge cannot retrieve a generated key for '{command.TableName}'. Supply the key before saving.");
            }

            return ResultSetMapping.LastInResultSet;
        }
    }
}
