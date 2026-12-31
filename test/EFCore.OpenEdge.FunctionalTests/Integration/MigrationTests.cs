using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using EFCore.OpenEdge.FunctionalTests.Unit.Scaffolding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration
{
    /// <summary>Runs real migration history, DDL, DML and rollback operations on a disposable OpenEdge database.</summary>
    [Collection("OpenEdge database")]
    public sealed class MigrationTests : OpenEdgeTestBase
    {
        /// <summary>Checks that a repeated migration has no effect and a downgrade reverts the tables.</summary>
        [Fact]
        public async Task AppliesAndRevertsSchemaAsync()
        {
            DbContextOptions<MigrationContext> options = base.CreateOptionsBuilder<MigrationContext>()
                .ConfigureOpenEdge(provider => provider.MigrationsHistoryTable("HISTORY_TEST_PROVIDER", "PUB"))
                .Options;
            await using MigrationContext context = new MigrationContext(options);
            IMigrator migrator = context.GetService<IMigrator>();
            IHistoryRepository history = context.GetService<IHistoryRepository>();
            try
            {
                await migrator.MigrateAsync(InitialOpenEdgeMigration.ID);
                Assert.True(history.Exists());
                migrator.Migrate(InitialOpenEdgeMigration.ID);
                HistoryRow applied = Assert.Single(await history.GetAppliedMigrationsAsync());
                Assert.Equal(InitialOpenEdgeMigration.ID, applied.MigrationId);

                string[] labels = await context.Database
                    .SqlQueryRaw<string>("SELECT Label FROM PUB.MIGRATED_TEST_PROVIDER ORDER BY Id")
                    .ToArrayAsync();
                Assert.Equal(new[] { "O'Brien", "Second" }, labels);

                long[] values = await context.Database
                    .SqlQueryRaw<long>("SELECT PUB.EF_TEST_SEQUENCE.NEXTVAL FROM SYSPROGRESS.SYSCALCTABLE")
                    .ToArrayAsync();
                Assert.Equal(5L, Assert.Single(values));

                using ServiceProvider services = OpenEdgeDesignServiceProvider.Create();
                IDatabaseModelFactory factory = services.GetRequiredService<IDatabaseModelFactory>();
                DatabaseModelFactoryOptions selection = new DatabaseModelFactoryOptions(schemas: ["PUB"]);
                DatabaseModel model = factory.Create(base.ConnectionString, selection);
                DatabaseSequence sequence = Assert.Single(model.Sequences, item => item.Name == "EF_TEST_SEQUENCE");
                Assert.Equal(5L, sequence.StartValue);
                Assert.Equal(2, sequence.IncrementBy);
                DatabaseTable migrated = Assert.Single(model.Tables, table => table.Name == "MIGRATED_TEST_PROVIDER");
                DatabaseIndex index = Assert.Single(migrated.Indexes);
                Assert.Equal("IX_MIGRATED_TEST_PROVIDER", index.Name);
                Assert.Equal("Label", Assert.Single(index.Columns).Name);

                await migrator.MigrateAsync(UpgradeOpenEdgeMigration.ID);
                string[] upgraded = await context.Database
                    .SqlQueryRaw<string>("SELECT Label FROM PUB.MIGRATED_TEST_PROVIDER")
                    .ToArrayAsync();
                Assert.Equal(new string('a', 130), Assert.Single(upgraded));
                long[] restarted = await context.Database
                    .SqlQueryRaw<long>("SELECT PUB.EF_TEST_SEQUENCE.NEXTVAL FROM SYSPROGRESS.SYSCALCTABLE")
                    .ToArrayAsync();
                Assert.Equal(31L, Assert.Single(restarted));
                await migrator.MigrateAsync(InitialOpenEdgeMigration.ID);
                string[] restored = await context.Database
                    .SqlQueryRaw<string>("SELECT Label FROM PUB.MIGRATED_TEST_PROVIDER ORDER BY Id")
                    .ToArrayAsync();
                Assert.Equal(labels, restored);
            }
            finally
            {
                if (await history.ExistsAsync())
                {
                    await migrator.MigrateAsync(Migration.InitialDatabase);
                    Assert.Empty(history.GetAppliedMigrations());
                    await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.HISTORY_TEST_PROVIDER");
                }
            }
        }
    }
}
