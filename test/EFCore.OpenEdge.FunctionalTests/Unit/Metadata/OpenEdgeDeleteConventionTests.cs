using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Metadata
{
    /// <summary>Checks the final delete behavior for one-to-one relationships that share a primary key.</summary>
    public sealed class OpenEdgeDeleteConventionTests
    {
        /// <summary>Inheritance links preserve EF's metadata and use a restrictive database constraint.</summary>
        [Fact]
        public void TptBaseLinkKeepsCascadeMetadataAndRestrictiveForeignKey()
        {
            using TptContext context = new TptContext();
            IEntityType derived = context.Model.FindEntityType(typeof(Derived));
            IForeignKey link = Assert.Single(derived.GetDeclaredForeignKeys());
            Assert.True(link.IsBaseLinking());
            Assert.Equal(DeleteBehavior.Cascade, link.DeleteBehavior);

            string sql = context.Database.GenerateCreateScript();
            Assert.Contains("REFERENCES \"PUB\".\"Principals\"", sql);
            Assert.DoesNotContain("ON DELETE CASCADE", sql);
        }

        /// <summary>Only implicit cascades across separate rows require client-side enforcement.</summary>
        [Theory]
        [InlineData("Shared", DeleteBehavior.Cascade)]
        [InlineData("Separate", DeleteBehavior.ClientCascade)]
        [InlineData("Configured", DeleteBehavior.Cascade)]
        public void DeleteBehaviorReflectsFinalTableMapping(string name, DeleteBehavior expected)
        {
            using DeleteConventionContext context = new DeleteConventionContext();
            IEntityType entity = context.Model.FindEntityType(name);
            IForeignKey relationship = Assert.Single(entity.GetForeignKeys());

            Assert.Equal(expected, relationship.DeleteBehavior);
        }

        private sealed class TptContext : DbContext
        {
            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
                => optionsBuilder.UseOpenEdge("DSN=ModelOnly", "PUB");

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Principal>().UseTptMappingStrategy().ToTable("Principals");
                modelBuilder.Entity<Derived>().ToTable("Derived");
            }
        }

        private class Principal
        {
            public int Id { get; set; }
        }

        private sealed class Derived : Principal;
    }
}
