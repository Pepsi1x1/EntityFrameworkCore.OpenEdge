using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EntityFrameworkCore.OpenEdge.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal
{
    /// <summary>Manages relational objects inside an existing OpenEdge database.</summary>
    public sealed class OpenEdgeDatabaseCreator(
        RelationalDatabaseCreatorDependencies dependencies,
        IRelationalTypeMappingSource typeMappingSource,
        IRawSqlCommandBuilder commandBuilder)
        : RelationalDatabaseCreator(dependencies)
    {
        /// <inheritdoc />
        public override bool Exists()
        {
            // OpenEdge requires a running broker. Preserve the actual ODBC error for EnsureCreated.
            IRelationalConnection connection = base.Dependencies.Connection;
            connection.Open(errorsExpected: true);
            connection.Close();
            return true;
        }

        /// <inheritdoc />
        public override async Task<bool> ExistsAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IRelationalConnection connection = base.Dependencies.Connection;
            await connection.OpenAsync(cancellationToken, errorsExpected: true).ConfigureAwait(false);
            await connection.CloseAsync().ConfigureAwait(false);
            return true;
        }

        /// <inheritdoc />
        public override void Create()
            => throw new NotSupportedException("Create and start the physical database with OpenEdge tools before creating tables.");

        /// <inheritdoc />
        public override void Delete()
            => throw new NotSupportedException("Physical database deletion requires OpenEdge administration tools.");

        /// <inheritdoc />
        public override bool HasTables()
        {
            RelationalCommandParameterObject parameters = this.CreateParameters();
            IRelationalCommand command = this.CreateTableCheck();
            object result = command.ExecuteScalar(parameters);
            return result is not null and not DBNull;
        }

        /// <inheritdoc />
        public override async Task<bool> HasTablesAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RelationalCommandParameterObject parameters = this.CreateParameters();
            IRelationalCommand command = this.CreateTableCheck();
            object result = await command.ExecuteScalarAsync(parameters, cancellationToken).ConfigureAwait(false);
            return result is not null and not DBNull;
        }

        private RelationalCommandParameterObject CreateParameters()
            => new RelationalCommandParameterObject(
                base.Dependencies.Connection, null, null, base.Dependencies.CurrentContext.Context,
                base.Dependencies.CommandLogger, Microsoft.EntityFrameworkCore.Diagnostics.CommandSource.Migrations);

        private IRelationalCommand CreateTableCheck()
        {
            DbContext context = base.Dependencies.CurrentContext.Context;
            IModel model = context.Model;
            // UseModel bypasses the model customizer. Unqualified tables in an
            // external model still belong to the connection's configured owner.
            string defaultSchema = model.GetDefaultSchema()
                ?? context.GetService<IDbContextOptions>().FindExtension<OpenEdgeOptionsExtension>()?.DefaultSchema
                ?? "pub";
            RelationalTypeMapping strings = typeMappingSource.GetMapping(typeof(string));
            string[] owners = model.GetRelationalModel().Tables
                .Select(table => table.Schema ?? defaultSchema)
                .DefaultIfEmpty(defaultSchema)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(owner => strings.GenerateSqlLiteral(owner.ToUpperInvariant()))
                .ToArray();
            string literals = string.Join(", ", owners);
            return commandBuilder.Build(
                $"SELECT TOP 1 1 FROM SYSPROGRESS.SYSTABLES WHERE TBLTYPE = 'T' AND UPPER(OWNER) IN ({literals})");
        }
    }
}
