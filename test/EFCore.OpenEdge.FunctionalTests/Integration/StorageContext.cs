using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.FunctionalTests.Integration
{
    /// <summary>Exercises provider defaults without pre-creating the table with raw SQL.</summary>
    public sealed class StorageContext(DbContextOptions<StorageContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<StorageRow>(entity =>
            {
                entity.ToTable("STORAGE_TEST_PROVIDER");
                entity.Property(row => row.Id).ValueGeneratedNever();
                entity.Property(row => row.Amount).HasPrecision(17, 4);
                entity.Property(row => row.Bytes).HasMaxLength(32);
                entity.Property(row => row.Label).HasMaxLength(80);
                entity.Property(row => row.ClobValue).HasMaxLength(80000);
                entity.HasIndex(row => row.Label);
            });
        }
    }
}
