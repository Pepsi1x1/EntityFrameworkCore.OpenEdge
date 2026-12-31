using System;
using System.Data.Odbc;
using System.Threading;
using System.Threading.Tasks;
using EntityFrameworkCore.OpenEdge.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Migrations.Internal
{
    /// <summary>Maintains EF migration history in the configured OpenEdge schema.</summary>
    public sealed class OpenEdgeHistoryRepository(HistoryRepositoryDependencies dependencies)
        : HistoryRepository(dependencies), IHistoryRepository
    {
        protected override string TableSchema => base.TableSchema
            ?? base.Dependencies.Options.FindExtension<OpenEdgeOptionsExtension>()?.DefaultSchema
            ?? "pub";

        protected override string ExistsSql
        {
            get
            {
                RelationalTypeMapping strings = base.Dependencies.TypeMappingSource.GetMapping(typeof(string));
                string owner = strings.GenerateSqlLiteral(this.TableSchema);
                string table = strings.GenerateSqlLiteral(base.TableName);
                return $"SELECT TOP 1 1 FROM SYSPROGRESS.SYSTABLES WHERE TBLTYPE = 'T' AND UPPER(OWNER) = UPPER({owner}) AND UPPER(TBL) = UPPER({table})";
            }
        }

        protected override bool InterpretExistsResult(object value) => value is not null and not DBNull;

        /// <inheritdoc />
        public override LockReleaseBehavior LockReleaseBehavior => LockReleaseBehavior.Transaction;

        // OpenEdge has no CREATE TABLE IF NOT EXISTS. Only a concurrent creation of the
        // same table is benign, and the catalog must confirm it before migrations run.
        bool IHistoryRepository.CreateIfNotExists()
        {
            if (base.Exists())
            {
                return false;
            }

            try
            {
                base.Create();
                return true;
            }
            catch (OdbcException exception) when (IsDuplicateTable(exception) && base.Exists())
            {
                return false;
            }
        }

        async Task<bool> IHistoryRepository.CreateIfNotExistsAsync(CancellationToken cancellationToken)
        {
            if (await base.ExistsAsync(cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            try
            {
                await base.CreateAsync(cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (OdbcException exception) when (IsDuplicateTable(exception))
            {
                if (!await base.ExistsAsync(cancellationToken).ConfigureAwait(false))
                {
                    throw;
                }

                return false;
            }
        }

        /// <inheritdoc />
        public override IMigrationsDatabaseLock AcquireDatabaseLock()
        {
            IRelationalCommand command = this.CreateLockCommand();
            RelationalCommandParameterObject parameters = this.CreateParameters();
            command.ExecuteNonQuery(parameters);
            return new TransactionLock(this);
        }

        /// <inheritdoc />
        public override async Task<IMigrationsDatabaseLock> AcquireDatabaseLockAsync(CancellationToken cancellationToken = default)
        {
            IRelationalCommand command = this.CreateLockCommand();
            RelationalCommandParameterObject parameters = this.CreateParameters();
            await command.ExecuteNonQueryAsync(parameters, cancellationToken).ConfigureAwait(false);
            return new TransactionLock(this);
        }

        private IRelationalCommand CreateLockCommand()
        {
            string table = base.SqlGenerationHelper.DelimitIdentifier(base.TableName, this.TableSchema);
            return base.Dependencies.RawSqlCommandBuilder.Build($"LOCK TABLE {table} IN EXCLUSIVE MODE");
        }

        private RelationalCommandParameterObject CreateParameters()
            => new RelationalCommandParameterObject(
                base.Dependencies.Connection, null, null, base.Dependencies.CurrentContext.Context,
                base.Dependencies.CommandLogger, CommandSource.Migrations);

        private static bool IsDuplicateTable(OdbcException exception)
            => exception.Errors.Count > 0 && exception.Errors[0].SQLState == "42S01";

        /// <inheritdoc />
        public override string GetCreateIfNotExistsScript() => base.GetCreateScript();

        /// <inheritdoc />
        public override string GetBeginIfNotExistsScript(string migrationId) => throw ConditionalScriptError();

        /// <inheritdoc />
        public override string GetBeginIfExistsScript(string migrationId) => throw ConditionalScriptError();

        /// <inheritdoc />
        public override string GetEndIfScript() => throw ConditionalScriptError();

        private static NotSupportedException ConditionalScriptError()
            => new NotSupportedException("OpenEdge SQL has no conditional DDL blocks. Generate a script between explicit migration versions or use Database.Migrate().");

        // The database releases this lock on commit or rollback, including aborted migrations.
        private sealed class TransactionLock(IHistoryRepository repository) : IMigrationsDatabaseLock
        {
            IHistoryRepository IMigrationsDatabaseLock.HistoryRepository => repository;

            /// <inheritdoc />
            public void Dispose()
            {
            }

            /// <inheritdoc />
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
