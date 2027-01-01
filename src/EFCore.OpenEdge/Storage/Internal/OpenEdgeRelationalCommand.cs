using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal
{
    /// <summary>Converts named markers once EF has populated the actual ODBC parameters.</summary>
    internal sealed class OpenEdgeRelationalCommand(
        RelationalCommandBuilderDependencies dependencies,
        IRelationalCommandTemplate template)
        : RelationalCommand(dependencies, template.CommandText, template.LogCommandText, template.Parameters)
    {
        // Check before EF opens the connection. ODBC's default async wrappers
        // otherwise return a cancelled task and lose the original failure site.
        /// <inheritdoc />
        public override Task<RelationalDataReader> ExecuteReaderAsync(
            RelationalCommandParameterObject parameterObject, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return base.ExecuteReaderAsync(parameterObject, cancellationToken);
        }

        /// <inheritdoc />
        public override Task<object> ExecuteScalarAsync(
            RelationalCommandParameterObject parameterObject, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return base.ExecuteScalarAsync(parameterObject, cancellationToken);
        }

        /// <inheritdoc />
        public override Task<int> ExecuteNonQueryAsync(
            RelationalCommandParameterObject parameterObject, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return base.ExecuteNonQueryAsync(parameterObject, cancellationToken);
        }

        /// <inheritdoc />
        public override DbCommand CreateDbCommand(
            RelationalCommandParameterObject parameterObject,
            Guid commandId,
            DbCommandMethod commandMethod)
        {
            DbCommand command = base.CreateDbCommand(parameterObject, commandId, commandMethod);
            try
            {
                OpenEdgeParameterBinder.Bind(command);
                return command;
            }
            catch
            {
                // Output parameters belong to the caller and must be reusable even after a binding error.
                command.Parameters.Clear();
                command.Dispose();
                throw;
            }
        }
    }
}
