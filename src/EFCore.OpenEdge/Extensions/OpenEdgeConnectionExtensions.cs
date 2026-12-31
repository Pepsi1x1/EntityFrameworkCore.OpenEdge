using System;
using System.Data.Odbc;
using EntityFrameworkCore.OpenEdge.Infrastructure;
using EntityFrameworkCore.OpenEdge.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Microsoft.EntityFrameworkCore
{
    /// <summary>Configures provider options and externally supplied ODBC connections.</summary>
    public static class OpenEdgeConnectionExtensions
    {
        /// <summary>Uses an existing ODBC connection. The caller retains ownership by default.</summary>
        public static DbContextOptionsBuilder UseOpenEdge(
            this DbContextOptionsBuilder optionsBuilder,
            OdbcConnection connection,
            bool contextOwnsConnection = false,
            Action<OpenEdgeDbContextOptionsBuilder> configure = null)
        {
            ArgumentNullException.ThrowIfNull(optionsBuilder);
            ArgumentNullException.ThrowIfNull(connection);
            OpenEdgeOptionsExtension current = optionsBuilder.Options.FindExtension<OpenEdgeOptionsExtension>()
                ?? new OpenEdgeOptionsExtension();
            RelationalOptionsExtension extension = current.WithConnection(connection, contextOwnsConnection);
            IDbContextOptionsBuilderInfrastructure infrastructure = optionsBuilder;
            infrastructure.AddOrUpdateExtension(extension);
            if (configure != null)
            {
                optionsBuilder.ConfigureOpenEdge(configure);
            }

            return optionsBuilder;
        }

        /// <summary>Uses an existing ODBC connection with a typed context.</summary>
        public static DbContextOptionsBuilder<TContext> UseOpenEdge<TContext>(
            this DbContextOptionsBuilder<TContext> optionsBuilder,
            OdbcConnection connection,
            bool contextOwnsConnection = false,
            Action<OpenEdgeDbContextOptionsBuilder> configure = null)
            where TContext : DbContext
        {
            UseOpenEdge((DbContextOptionsBuilder)optionsBuilder, connection, contextOwnsConnection, configure);
            return optionsBuilder;
        }

        /// <summary>Configures command timeout, migrations, and other OpenEdge relational options.</summary>
        public static DbContextOptionsBuilder ConfigureOpenEdge(
            this DbContextOptionsBuilder optionsBuilder, Action<OpenEdgeDbContextOptionsBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(optionsBuilder);
            ArgumentNullException.ThrowIfNull(configure);
            OpenEdgeDbContextOptionsBuilder provider = new OpenEdgeDbContextOptionsBuilder(optionsBuilder);
            configure(provider);
            return optionsBuilder;
        }

        /// <summary>Configures relational options while preserving the context type.</summary>
        public static DbContextOptionsBuilder<TContext> ConfigureOpenEdge<TContext>(
            this DbContextOptionsBuilder<TContext> optionsBuilder, Action<OpenEdgeDbContextOptionsBuilder> configure)
            where TContext : DbContext
        {
            ConfigureOpenEdge((DbContextOptionsBuilder)optionsBuilder, configure);
            return optionsBuilder;
        }

        /// <summary>Returns whether this context uses the OpenEdge provider.</summary>
        public static bool IsOpenEdge(this DatabaseFacade database)
        {
            ArgumentNullException.ThrowIfNull(database);
            string assembly = typeof(OpenEdgeOptionsExtension).Assembly.GetName().Name;
            return database.ProviderName == assembly;
        }
    }
}
