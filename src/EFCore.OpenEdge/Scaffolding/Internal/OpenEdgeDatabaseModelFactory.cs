using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.Extensions.Logging;

namespace EntityFrameworkCore.OpenEdge.Scaffolding.Internal
{
    /// <summary>
    /// Reverse engineers OpenEdge SQL tables and views visible in the current catalog.
    /// </summary>
    public class OpenEdgeDatabaseModelFactory : IDatabaseModelFactory
    {
        private readonly ILogger logger;

        /// <summary>
        /// Creates a database model factory that reports missing objects to the design tools.
        /// </summary>
        public OpenEdgeDatabaseModelFactory(IDiagnosticsLogger<DbLoggerCategory.Scaffolding> logger)
        {
            this.logger = logger.Logger;
        }

        /// <inheritdoc />
        public DatabaseModel Create(string connectionString, DatabaseModelFactoryOptions options)
        {
            using OdbcConnection connection = new OdbcConnection(connectionString);
            return this.Create(connection, options);
        }

        /// <inheritdoc />
        public DatabaseModel Create(DbConnection connection, DatabaseModelFactoryOptions options)
        {
            bool openedHere = connection.State != ConnectionState.Open;
            if (openedHere)
            {
                connection.Open();
            }

            try
            {
                OpenEdgeCatalog catalog = new OpenEdgeCatalog(connection, options, this.logger);
                return catalog.ReadModel();
            }
            finally
            {
                if (openedHere)
                {
                    connection.Close();
                }
            }
        }
    }
}
