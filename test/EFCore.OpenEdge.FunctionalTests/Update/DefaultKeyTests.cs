using System;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Update;

/// <summary>Verifies readback by a composite key containing a database default.</summary>
[Collection("OpenEdge database")]
public sealed class DefaultKeyTests : OpenEdgeTestBase
{
    /// <summary>The readback uses the converted default and all supplied key parts.</summary>
    [Fact]
    public async Task ReadsConvertedConstantAndRejectsUnknownGeneratedKey()
    {
        await using KeyContext context = new KeyContext(base.CreateOptionsBuilder<KeyContext>().Options);
        await context.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        try
        {
            context.Add(new KeyRow { Id = 1, Part = 3, Revision = 4, Stamp = 15 });
            context.SaveChanges();

            KeyRow row = new KeyRow { Id = 1, Revision = 4 };
            context.Add(row);
            Assert.True(context.Entry(row).Property(e => e.Part).IsTemporary);
            await context.SaveChangesAsync();
            Assert.Equal(7, row.Part);
            Assert.Equal(42, row.Stamp);
            context.ChangeTracker.Clear();
            KeyRow stored = await context.Set<KeyRow>().SingleAsync(e => e.Stamp == 42);
            Assert.Equal(7, stored.Part);
            Assert.Equal(4, stored.Revision);

            context.Add(new KeyRow { Id = 2, Part = 3 });
            NotSupportedException error = Assert.Throws<NotSupportedException>(() => context.SaveChanges());
            Assert.Contains("cannot retrieve a generated key", error.Message);
            Assert.Equal(2, await context.Set<KeyRow>().CountAsync());
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync("DROP TABLE PUB.DEFAULT_KEY_TEST_PROVIDER");
        }
    }

    private sealed class KeyRow
    {
        public int Id { get; set; }
        public int Part { get; set; }
        public int Revision { get; set; }
        public int Stamp { get; set; }
    }

    private sealed class KeyContext(DbContextOptions<KeyContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            EntityTypeBuilder<KeyRow> row = modelBuilder.Entity<KeyRow>();
            row.ToTable("DEFAULT_KEY_TEST_PROVIDER", "PUB");
            row.HasKey(e => new { e.Id, e.Part, e.Revision });
            row.Property(e => e.Part).HasConversion<string>().HasMaxLength(12).HasDefaultValue(7);
            row.Property(e => e.Revision).HasDefaultValueSql("11");
            row.Property(e => e.Stamp).HasDefaultValue(42);
        }
    }
}
