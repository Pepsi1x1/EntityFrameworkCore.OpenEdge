using System.Data.Common;
using EntityFrameworkCore.OpenEdge.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities
{
    /// <summary>Supplies OpenEdge services to relational specification tests that construct their own contexts.</summary>
    public sealed class OpenEdgeTestHelpers : RelationalTestHelpers
    {
        /// <summary>Gets the provider-specific test helpers.</summary>
        public static OpenEdgeTestHelpers Instance { get; } = new OpenEdgeTestHelpers();

        private OpenEdgeTestHelpers()
        {
            ServiceCollection services = new ServiceCollection();
            services.AddEntityFrameworkOpenEdge();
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
            => services.AddEntityFrameworkOpenEdge();

        /// <inheritdoc />
        public override DbContextOptionsBuilder UseProviderOptions(DbContextOptionsBuilder optionsBuilder)
        {
            string connectionString = OpenEdgeTestDatabase.GetConnectionString();
            return optionsBuilder.UseOpenEdge(connectionString, "EFSPEC_HELPERS");
        }
    }
}
