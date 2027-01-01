using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Metadata
{
    internal sealed class LongIdentifierContext : DbContext
    {
        internal const string TABLE = "SelfReferencingAccount";
        internal const string PREFIX = "AccountOwnerIdentificationNumber";

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseOpenEdge("DSN=ModelOnly");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            EntityTypeBuilder accounts = modelBuilder.Entity(TABLE);
            accounts.ToTable(TABLE);
            accounts.Property<int>("Id");
            accounts.HasKey("Id");
            accounts.Property<string>(PREFIX + "Branch");
            accounts.Property<string>(PREFIX + "Region");
            accounts.Property<string>("LocalCode").HasColumnName("ExplicitName");
            accounts.HasIndex([PREFIX + "Branch"], PREFIX + "BranchIndex");
            accounts.HasIndex([PREFIX + "Region"], PREFIX + "RegionIndex");
            accounts.HasIndex(["LocalCode"], PREFIX + "LocalIndex").HasDatabaseName(PREFIX[..30] + "_1");

            accounts.HasOne(TABLE, null).WithMany().HasForeignKey("PrimaryParentId");
            accounts.HasOne(TABLE, null).WithMany().HasForeignKey("SecondaryParentId");
        }
    }
}
