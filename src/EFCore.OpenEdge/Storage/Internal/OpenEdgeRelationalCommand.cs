using System;
using System.Data.Common;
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
