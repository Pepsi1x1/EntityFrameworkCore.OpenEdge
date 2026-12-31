#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
            return GetReadbackMapping(command, out requiresTransaction);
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

            // A separate SELECT can only identify the inserted row by a key known before the write.
            if (!command.ColumnModifications.Any(column => column.IsKey)
                || command.ColumnModifications.Any(column => column.IsKey && column.IsRead))
            {
                throw new NotSupportedException(
                    $"OpenEdge cannot retrieve a generated key for '{command.TableName}'. Supply the key before saving.");
            }

            return ResultSetMapping.LastInResultSet;
        }
    }
}
