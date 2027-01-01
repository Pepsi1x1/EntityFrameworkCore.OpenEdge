using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Metadata
{
    internal sealed class DeleteConventionContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseOpenEdge("DSN=ModelOnly");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            AddEntity(modelBuilder, "Principal", "Accounts");
            EntityTypeBuilder shared = AddEntity(modelBuilder, "Shared", "Accounts");
            shared.HasOne("Principal", null).WithOne().HasForeignKey("Shared", "Id");

            EntityTypeBuilder separate = AddEntity(modelBuilder, "Separate", "Settings");
            separate.HasOne("Principal", null).WithOne().HasForeignKey("Separate", "Id");

            EntityTypeBuilder configured = AddEntity(modelBuilder, "Configured", "Preferences");
            configured.HasOne("Principal", null).WithOne().HasForeignKey("Configured", "Id")
                .OnDelete(DeleteBehavior.Cascade);
        }

        private static EntityTypeBuilder AddEntity(ModelBuilder modelBuilder, string name, string table)
        {
            EntityTypeBuilder entity = modelBuilder.Entity(name);
            entity.ToTable(table);
            entity.Property<int>("Id");
            entity.HasKey("Id");
            return entity;
        }
    }
}
