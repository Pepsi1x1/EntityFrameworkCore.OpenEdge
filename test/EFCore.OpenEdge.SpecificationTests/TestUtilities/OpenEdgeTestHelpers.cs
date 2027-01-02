using System.Data.Common;
using EntityFrameworkCore.OpenEdge.Extensions;
using EntityFrameworkCore.OpenEdge.Metadata.Conventions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities
{
    /// <summary>Supplies OpenEdge services to relational specification tests that construct their own contexts.</summary>
    public sealed class OpenEdgeTestHelpers : RelationalTestHelpers
    {
        private readonly bool stableTableNames;

        /// <summary>Gets the provider-specific test helpers.</summary>
        public static OpenEdgeTestHelpers Instance { get; } = new OpenEdgeTestHelpers();

        // The migration fixture creates all its models from scratch, including those renamed later.
        internal static OpenEdgeTestHelpers Migrations { get; } = new OpenEdgeTestHelpers(stableTableNames: true);

        private OpenEdgeTestHelpers(bool stableTableNames = false)
        {
            this.stableTableNames = stableTableNames;
            ServiceCollection services = new ServiceCollection();
            this.AddProviderServices(services);
            using ServiceProvider provider = services.BuildServiceProvider();
            this.LoggingDefinitions = provider.GetRequiredService<LoggingDefinitions>();
        }

        /// <inheritdoc />
        public override LoggingDefinitions LoggingDefinitions { get; }

        // EF's test helper starts a transaction on an outer context. Each inner context shares
        // its ODBC connection and must enlist explicitly without taking ownership of the transaction.
        internal static void EnlistContext(DatabaseFacade facade, IDbContextTransaction transaction)
        {
            DbTransaction sharedTransaction = transaction.GetDbTransaction();
            facade.UseTransaction(sharedTransaction);
        }

        /// <inheritdoc />
        public override IServiceCollection AddProviderServices(IServiceCollection services)
        {
            services.AddEntityFrameworkOpenEdge();
            if (this.stableTableNames)
            {
                services.AddScoped<IConventionSetPlugin, OpenEdgeStablePrimaryKeyNameConvention>();
                services.AddScoped<IConventionSetPlugin, OpenEdgeStableDumpNameConvention>();
            }

            return services;
        }

        /// <inheritdoc />
        public override DbContextOptionsBuilder UseProviderOptions(DbContextOptionsBuilder optionsBuilder)
        {
            string connectionString = OpenEdgeTestDatabase.GetConnectionString();
            return optionsBuilder.UseOpenEdge(connectionString, "EFSPEC_HELPERS");
        }
    }
}
