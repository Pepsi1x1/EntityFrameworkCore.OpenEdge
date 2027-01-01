#nullable enable

using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks how optional joined rows contribute to a partition's ordering.</summary>
    public sealed class OpenEdgeOptionalRankingTests
    {
        /// <summary>A missing to-one dependent cannot change the rank of its parent.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void OmitsUniqueDependentTieBreaker(bool filtered)
        {
            using FamilyContext context = CreateContext();
            IQueryable<Parent> parents = context.Set<Parent>().Include(parent => parent.Detail);
            if (!filtered)
            {
                parents = parents.IgnoreQueryFilters();
            }

            string sql = parents.GroupBy(parent => parent.Category)
                .Select(bucket => bucket.OrderBy(parent => parent.Id).First())
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Contains("LEFT JOIN", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" <= \"\\w+\"[.]\"Id\"", sql);
            Assert.DoesNotMatch("\"oe_rank_\\w+\"[.]\"DetailId\"", sql);
        }

        /// <summary>An ordinary left join can multiply rows and still needs the dependent's key.</summary>
        [Fact]
        public void RetainsNonUniqueDependentTieBreaker()
        {
            using FamilyContext context = CreateContext();
            string sql = (
                from parent in context.Set<Parent>()
                join detail in context.Set<Detail>() on parent.Id equals detail.OwnerGroup into matches
                from detail in matches.DefaultIfEmpty()
                group new { parent, detail } by parent.Category into rows
                select rows.OrderBy(row => row.parent.Id).First())
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"DetailId\" < \"\\w+\"[.]\"DetailId\"", sql);
        }

        private static FamilyContext CreateContext()
        {
            DbContextOptions<FamilyContext> options = new DbContextOptionsBuilder<FamilyContext>()
                .UseOpenEdge("DSN=Offline").Options;
            return new FamilyContext(options);
        }

        private sealed class FamilyContext(DbContextOptions<FamilyContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Parent>().HasOne(parent => parent.Detail)
                    .WithOne().HasForeignKey<Detail>(detail => detail.ParentId);
                modelBuilder.Entity<Detail>().HasQueryFilter(detail => !detail.Removed);
            }
        }

        private sealed class Parent
        {
            public int Id { get; set; }
            public int Category { get; set; }
            public Detail? Detail { get; set; }
        }

        private sealed class Detail
        {
            public int DetailId { get; set; }
            public int? ParentId { get; set; }
            public int OwnerGroup { get; set; }
            public bool Removed { get; set; }
        }
    }
}
