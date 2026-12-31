using System;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal
{
    /// <summary>Exposes the transaction capabilities of the OpenEdge ODBC driver.</summary>
    public sealed class OpenEdgeTransactionFactory(RelationalTransactionFactoryDependencies dependencies)
        : RelationalTransactionFactory(dependencies)
    {
        /// <inheritdoc />
        public override RelationalTransaction Create(
            IRelationalConnection connection,
            DbTransaction transaction,
            Guid transactionId,
            IDiagnosticsLogger<DbLoggerCategory.Database.Transaction> logger,
            bool transactionOwned)
            => new OpenEdgeTransaction(
                connection, transaction, transactionId, logger, transactionOwned, base.Dependencies.SqlGenerationHelper);

        private sealed class OpenEdgeTransaction(
            IRelationalConnection connection,
            DbTransaction transaction,
            Guid transactionId,
            IDiagnosticsLogger<DbLoggerCategory.Database.Transaction> logger,
            bool transactionOwned,
            ISqlGenerationHelper helper)
            : RelationalTransaction(connection, transaction, transactionId, logger, transactionOwned, helper)
        {
            public override bool SupportsSavepoints => false;
        }
    }
}
