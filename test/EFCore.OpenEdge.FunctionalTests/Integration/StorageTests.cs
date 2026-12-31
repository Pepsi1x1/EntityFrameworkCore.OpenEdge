using System;
using System.Data;
using System.Data.Odbc;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration
{
    /// <summary>Checks schema creation and driver-level round trips using a live OpenEdge connection.</summary>
    [Collection("OpenEdge database")]
    public sealed class StorageTests : OpenEdgeTestBase
    {
        /// <summary>Checks that probes and context disposal preserve caller-owned open connections.</summary>
        [Fact]
        public async Task CallerOwnsOpenConnectionAsync()
        {
            using OdbcConnection connection = new OdbcConnection(base.ConnectionString);
            connection.Open();
            DbContextOptions<StorageContext> options = new DbContextOptionsBuilder<StorageContext>()
                .UseOpenEdge(connection, configure: provider => provider.DefaultSchema("PUB").CommandTimeout(15))
                .Options;
            await using (StorageContext context = new StorageContext(options))
            {
                Assert.True(context.Database.IsOpenEdge());
                Assert.Equal(15, context.Database.GetCommandTimeout());
                Assert.True(context.Database.CanConnect());
                Assert.True(await context.Database.CanConnectAsync());
                await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync();
                Assert.False(transaction.SupportsSavepoints);
                await transaction.RollbackAsync();
            }

            Assert.Equal(ConnectionState.Open, connection.State);
        }

        /// <summary>Creates a table from EF metadata and verifies parameters through the ODBC reader.</summary>
        [Fact]
        public async Task RoundTripsOpenEdgeTypesAsync()
        {
            DbContextOptions<StorageContext> options = base.CreateOptionsBuilder<StorageContext>().Options;
            await using StorageContext context = new StorageContext(options);
            IRelationalDatabaseCreator creator = context.GetService<IRelationalDatabaseCreator>();
            await creator.CreateTablesAsync();
            try
            {
                Assert.True(creator.HasTables());
                Assert.True(await creator.HasTablesAsync());
                Assert.False(await context.Database.EnsureCreatedAsync());

                StorageRow row = new StorageRow
                {
                    Id = Guid.NewGuid(),
                    TimestampValue = new DateTime(2025, 5, 4, 3, 2, 1, 123),
                    ZonedValue = new DateTimeOffset(2025, 5, 4, 3, 2, 1, 456, TimeSpan.FromHours(2)),
                    DayValue = new DateOnly(2024, 2, 29),
                    ClockValue = new TimeOnly(13, 47, 28),
                    Amount = 123456.7891m,
                    Bytes = [0, 1, 42, 255],
                    Label = "O'Brien",
                    Enabled = true
                };

                context.Add(row);
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();
                StorageRow result = await context.Set<StorageRow>().SingleAsync(item => item.Id == row.Id);

                Assert.Equal(row.Id, result.Id);
                Assert.Equal(row.TimestampValue, result.TimestampValue);
                Assert.Equal(row.ZonedValue, result.ZonedValue);
                Assert.Equal(row.ZonedValue.Offset, result.ZonedValue.Offset);
                Assert.Equal(row.DayValue, result.DayValue);
                Assert.Equal(row.ClockValue, result.ClockValue);
                Assert.Equal(row.Amount, result.Amount);
                Assert.Equal(row.Bytes, result.Bytes);
                Assert.Equal(row.Label, result.Label);
                Assert.Equal(row.Enabled, result.Enabled);
            }
            finally
            {
                await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.STORAGE_TEST_PROVIDER");
            }
        }
    }
}
