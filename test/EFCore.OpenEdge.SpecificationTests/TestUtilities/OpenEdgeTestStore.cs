using System;
using System.Data;
using System.Data.Odbc;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities
{
    /// <summary>Uses a distinct SQL owner for each EF specification store on one disposable database.</summary>
    public sealed class OpenEdgeTestStore : RelationalTestStore
    {
        private readonly OpenEdgeTestSchema schema;
        private readonly bool openOnDemand;

        internal OpenEdgeTestStore(string name, bool shared, bool openOnDemand = false)
            : base(name, shared, new OdbcConnection(OpenEdgeTestDatabase.GetConnectionString()))
        {
            this.openOnDemand = openOnDemand;

            // Store names can exceed the identifier limit. The hash makes short, stable owner names.
            string identity = shared ? name : Guid.NewGuid().ToString("N");
            byte[] bytes = Encoding.UTF8.GetBytes(identity);
            byte[] digest = SHA256.HashData(bytes);
            string suffix = Convert.ToHexString(digest, 0, 10);
            this.schema = new OpenEdgeTestSchema($"EFSPEC_{suffix}");
        }

        internal string SchemaName => this.schema.Name;

        /// <inheritdoc />
        public override async Task<TestStore> InitializeAsync(
            IServiceProvider? serviceProvider,
            Func<DbContext>? createContext,
            Func<DbContext, Task>? seed = null,
            Func<DbContext, Task>? clean = null)
        {
            if (!base.Shared)
            {
                // EF reuses a nonshared test store across unrelated models in the
                // same class. Retire the previous session before rebuilding the schema.
                if (base.ConnectionState == ConnectionState.Open)
                {
                    this.CloseConnection();
                }

                OdbcConnection.ReleaseObjectPool();
            }

            TestStore store = await base.InitializeAsync(serviceProvider, createContext, seed, clean);
            if (this.openOnDemand)
            {
                // An idle shared session can leave OpenEdge schema notifications pending
                // until DDL commits on the fixture's nonshared store fail. EF reopens this
                // connection for each operation and the interceptor restores its owner.
                this.CloseConnection();
            }

            return store;
        }

        /// <inheritdoc />
        public override DbContextOptionsBuilder AddProviderOptions(DbContextOptionsBuilder builder)
        {
            if (base.UseConnectionString)
            {
                builder.UseOpenEdge(base.ConnectionString, this.schema.Name);
            }
            else
            {
                OdbcConnection connection = (OdbcConnection)base.Connection;
                builder.UseOpenEdge(connection, configure: provider => provider.DefaultSchema(this.schema.Name));
            }

            if (base.Shared && RelationalOptionsExtension.Extract(builder.Options).QuerySplittingBehavior == null)
            {
                builder.ConfigureOpenEdge(provider => provider.UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery));
            }

            return builder.AddInterceptors(this.schema);
        }

        /// <inheritdoc />
        public override void OpenConnection()
        {
            base.OpenConnection();
            this.schema.SelectOwner(base.Connection);
        }

        /// <inheritdoc />
        public override async Task OpenConnectionAsync()
        {
            await base.OpenConnectionAsync();
            this.schema.SelectOwner(base.Connection);
        }

        /// <inheritdoc />
        public override async Task CleanAsync(DbContext context, bool createTables = true)
        {
            bool openedHere = base.ConnectionState != ConnectionState.Open;
            if (openedHere)
            {
                await this.OpenConnectionAsync();
            }

            try
            {
                IModel model = context.GetService<IDesignTimeModel>().Model;
                this.schema.TrackSequences(model.GetSequences());
                IOpenEdgeStoreCleanup? cleanup = context.GetInfrastructure().GetService<IOpenEdgeStoreCleanup>();
                cleanup?.Reset((OdbcConnection)base.Connection, this.schema.Name);
                this.schema.Reset((OdbcConnection)base.Connection);
                if (createTables)
                {
                    IRelationalDatabaseCreator creator = context.GetService<IRelationalDatabaseCreator>();
                    CoreOptionsExtension? options = context.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>();
                    if (options?.AsyncSeeder != null || options?.Seeder != null)
                    {
                        // Use EF's seeding lifecycle after the schema reset. CreateTables alone
                        // only applies migrations data and never invokes UseAsyncSeeding.
                        await creator.EnsureCreatedAsync();
                    }
                    else
                    {
                        await creator.CreateTablesAsync();
                    }
                }
            }
            finally
            {
                if (openedHere)
                {
                    this.CloseConnection();
                }
            }
        }

        /// <inheritdoc />
        public override async ValueTask DisposeAsync()
        {
            try
            {
                if (!base.Shared && base.ConnectionState == ConnectionState.Open)
                {
                    this.schema.Reset((OdbcConnection)base.Connection);
                }
            }
            finally
            {
                await base.DisposeAsync();
            }
        }
    }
}
