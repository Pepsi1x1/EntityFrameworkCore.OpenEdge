using System;
using EntityFrameworkCore.OpenEdge.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Microsoft.EntityFrameworkCore
{
    /// <summary>Configures OpenEdge connections and relational options.</summary>
    public static class OpenEdgeDbContextOptionsBuilderExtensions
    {
        /// <summary>
        /// Configures the context to connect to an OpenEdge database.
        /// </summary>
        /// <param name="optionsBuilder">The builder being used to configure the context.</param>
        /// <param name="connectionString">The connection string of the database to connect to.</param>
        /// <param name="optionsAction">An optional action to allow additional configuration.</param>
        /// <returns>The options builder so that further configuration can be chained.</returns>
        public static DbContextOptionsBuilder UseOpenEdge(
            this DbContextOptionsBuilder optionsBuilder,
            string connectionString,
            Action<DbContextOptionsBuilder> optionsAction = null)
        {
            return UseOpenEdge(optionsBuilder, connectionString, defaultSchema: null, optionsAction);
        }

        /// <summary>
        /// Configures the context to connect to an OpenEdge database with a specific default schema.
        /// </summary>
        /// <param name="optionsBuilder">The builder being used to configure the context.</param>
        /// <param name="connectionString">The connection string of the database to connect to.</param>
        /// <param name="defaultSchema">The default schema to use for tables when not explicitly specified. Defaults to "pub" if null.</param>
        /// <param name="optionsAction">An optional action to allow additional configuration.</param>
        /// <returns>The options builder so that further configuration can be chained.</returns>
        public static DbContextOptionsBuilder UseOpenEdge(
            this DbContextOptionsBuilder optionsBuilder,
            string connectionString,
            string defaultSchema,
            Action<DbContextOptionsBuilder> optionsAction = null)
        {
            /*
             * Adds the OpenEdgeOptionsExtension extension to the internal collection.
             * 
             *   // Without this pattern, users would need to do:
             *    services.AddEntityFrameworkOpenEdge();  // Manual registration
             *    services.AddDbContext<MyContext>(options => 
             *      options.UseOpenEdge("connection"));
             *
             *    // With this pattern, users only need:
             *    services.AddDbContext<MyContext>(options => 
             *      options.UseOpenEdge("connection"));  // Automatic registration
             */
            ArgumentNullException.ThrowIfNull(optionsBuilder);
            RelationalOptionsExtension extension = GetOrCreateExtension(optionsBuilder).WithConnectionString(connectionString);

            if (defaultSchema != null)
            {
                extension = ((OpenEdgeOptionsExtension)extension).WithDefaultSchema(defaultSchema);
            }

            optionsBuilder.ApplyOpenEdgeOptions(extension);

            optionsAction?.Invoke(optionsBuilder);

            return optionsBuilder;
        }

        /// <summary>
        /// Configures the context to connect to an OpenEdge database.
        /// </summary>
        /// <typeparam name="TContext">The type of context to be configured.</typeparam>
        /// <param name="optionsBuilder">The builder being used to configure the context.</param>
        /// <param name="connectionString">The connection string of the database to connect to.</param>
        /// <param name="optionsAction">An optional action to allow additional configuration.</param>
        /// <returns>The options builder so that further configuration can be chained.</returns>
        public static DbContextOptionsBuilder<TContext> UseOpenEdge<TContext>(
            this DbContextOptionsBuilder<TContext> optionsBuilder,
            string connectionString,
            Action<DbContextOptionsBuilder> optionsAction = null)
            where TContext : DbContext
            => UseOpenEdge(optionsBuilder, connectionString, defaultSchema: null, optionsAction);

        /// <summary>
        /// Configures the context to connect to an OpenEdge database with a specific default schema.
        /// </summary>
        /// <typeparam name="TContext">The type of context to be configured.</typeparam>
        /// <param name="optionsBuilder">The builder being used to configure the context.</param>
        /// <param name="connectionString">The connection string of the database to connect to.</param>
        /// <param name="defaultSchema">The default schema to use for tables when not explicitly specified. Defaults to "pub" if null.</param>
        /// <param name="optionsAction">An optional action to allow additional configuration.</param>
        /// <returns>The options builder so that further configuration can be chained.</returns>
        public static DbContextOptionsBuilder<TContext> UseOpenEdge<TContext>(
            this DbContextOptionsBuilder<TContext> optionsBuilder,
            string connectionString,
            string defaultSchema,
            Action<DbContextOptionsBuilder> optionsAction = null)
            where TContext : DbContext
            => (DbContextOptionsBuilder<TContext>)UseOpenEdge(
                (DbContextOptionsBuilder)optionsBuilder, connectionString, defaultSchema, optionsAction);

        internal static void ApplyOpenEdgeOptions(
            this DbContextOptionsBuilder optionsBuilder, RelationalOptionsExtension extension)
        {
            IDbContextOptionsBuilderInfrastructure infrastructure = optionsBuilder;
            infrastructure.AddOrUpdateExtension(extension);
            // EF adds its relational defaults only for warnings the caller has
            // not configured. Both connection overloads must apply the same rules.
            CoreOptionsExtension core = optionsBuilder.Options.FindExtension<CoreOptionsExtension>() ?? new CoreOptionsExtension();
            infrastructure.AddOrUpdateExtension(RelationalOptionsExtension.WithDefaultWarningConfiguration(core));
        }

        private static OpenEdgeOptionsExtension GetOrCreateExtension(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.Options.FindExtension<OpenEdgeOptionsExtension>() ?? new OpenEdgeOptionsExtension();
    }
}
