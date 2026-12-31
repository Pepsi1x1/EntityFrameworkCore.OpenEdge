using System.Text;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Update
{
    /// <summary>Checks empty VARBINARY values in tracked writes and generated-value lookups.</summary>
    [Collection("OpenEdge database")]
    public sealed class BinaryWriteTests : OpenEdgeTestBase
    {
        /// <summary>Distinguishes empty binary values from a single zero byte across inserts, updates and deletes.</summary>
        [Fact]
        public async Task EmptyBinaryKeyAndConvertedConcurrencyTokenRoundTripAsync()
        {
            DbContextOptions<BinaryContext> options = base.CreateOptionsBuilder<BinaryContext>().Options;
            await using BinaryContext context = new BinaryContext(options);
            IRelationalDatabaseCreator creator = context.GetService<IRelationalDatabaseCreator>();
            await creator.CreateTablesAsync();
            try
            {
                BinaryRow row = new BinaryRow { Id = [], Data = [], Token = string.Empty };
                context.Add(row);
                await context.SaveChangesAsync();
                Assert.Equal(42, row.Stamp);

                context.ChangeTracker.Clear();
                BinaryRow inserted = await context.Set<BinaryRow>().SingleAsync();
                Assert.Empty(inserted.Id);
                Assert.Empty(inserted.Data);
                Assert.Empty(inserted.Token);

                inserted.Data = [0];
                inserted.Token = "changed";
                context.SaveChanges();
                context.ChangeTracker.Clear();
                BinaryRow updated = await context.Set<BinaryRow>().SingleAsync();
                Assert.Equal(new byte[] { 0 }, updated.Data);
                Assert.Equal("changed", updated.Token);

                updated.Data = [];
                updated.Token = string.Empty;
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();
                BinaryRow cleared = await context.Set<BinaryRow>().SingleAsync();
                Assert.Empty(cleared.Data);
                Assert.Empty(cleared.Token);

                context.Remove(cleared);
                int deleted = context.SaveChanges();
                Assert.Equal(1, deleted);
            }
            finally
            {
                await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.BINARY_WRITE_TEST_PROVIDER");
            }
        }

        private sealed class BinaryRow
        {
            public byte[] Id { get; set; }
            public byte[] Data { get; set; }
            public string Token { get; set; }
            public int Stamp { get; set; }
        }

        private sealed class BinaryContext(DbContextOptions<BinaryContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                base.OnModelCreating(modelBuilder);
                EntityTypeBuilder<BinaryRow> row = modelBuilder.Entity<BinaryRow>();
                row.ToTable("BINARY_WRITE_TEST_PROVIDER", "PUB");
                row.Property(value => value.Id).ValueGeneratedNever();
                row.Property(value => value.Data).HasMaxLength(128);
                StringToBytesConverter converter = new StringToBytesConverter(Encoding.UTF8);
                row.Property(value => value.Token).HasConversion(converter).HasMaxLength(128).IsConcurrencyToken();
                row.Property(value => value.Stamp).HasDefaultValue(42);
            }
        }
    }
}
