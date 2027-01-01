using System;
using System.Data;
using System.Data.Odbc;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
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
                await this.CheckExternalModelOwnerAsync(context);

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
                    Enabled = true,
                    LargeInteger = 5678901234L,
                    SmallInteger = -233,
                    TinyInteger = sbyte.MinValue,
                    UnsignedByte = byte.MaxValue,
                    DoubleValue = 456.25,
                    SingleValue = 23.5f,
                    TimeValue = new TimeSpan(17, 24, 32),
                    BlobValue = new byte[40000],
                    ClobValue = new string('j', 40000)
                };

                row.BlobValue[0] = 42;
                row.BlobValue[^1] = 255;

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
                Assert.Equal(row.LargeInteger, result.LargeInteger);
                Assert.Equal(row.SmallInteger, result.SmallInteger);
                Assert.Equal(row.TinyInteger, result.TinyInteger);
                Assert.Equal(row.UnsignedByte, result.UnsignedByte);
                Assert.Equal(row.DoubleValue, result.DoubleValue);
                Assert.Equal(row.SingleValue, result.SingleValue);
                Assert.Equal(row.TimeValue, result.TimeValue);
                Assert.Null(result.OptionalBit);
                Assert.Equal(row.BlobValue, result.BlobValue);
                Assert.Equal(row.ClobValue, result.ClobValue);

                result.OptionalBit = true;
                result.ClobValue = null;
                result.BlobValue = null;
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();
                StorageRow changed = await context.Set<StorageRow>().SingleAsync();
                Assert.True(changed.OptionalBit);
                Assert.Null(changed.ClobValue);
                Assert.Null(changed.BlobValue);
            }
            finally
            {
                await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.STORAGE_TEST_PROVIDER");
            }
        }

        private async Task CheckExternalModelOwnerAsync(StorageContext source)
        {
            // PUB contains the table just created. A schema-less external model
            // on a different owner must not find that table during initialization.
            ModelBuilder builder = new ModelBuilder(ConventionSet.CreateConventionSet(source));
            builder.Entity<StorageRow>();
            string owner = "EF_EMPTY_" + Guid.NewGuid().ToString("N")[..16];
            DbContextOptions<StorageContext> options = new DbContextOptionsBuilder<StorageContext>()
                .UseOpenEdge(base.ConnectionString, owner)
                .UseModel(builder.FinalizeModel())
                .Options;
            await using StorageContext other = new StorageContext(options);
            Assert.Null(other.Model.GetDefaultSchema());
            IRelationalDatabaseCreator creator = other.GetService<IRelationalDatabaseCreator>();
            Assert.False(creator.HasTables());
            Assert.False(await creator.HasTablesAsync());
        }
    }
}
