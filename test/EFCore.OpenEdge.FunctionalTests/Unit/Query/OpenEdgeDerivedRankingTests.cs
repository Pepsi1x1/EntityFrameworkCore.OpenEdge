#nullable enable

using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks the row identity and alias scope used by partitioned OpenEdge queries.</summary>
    public sealed class OpenEdgeDerivedRankingTests
    {
        /// <summary>Both concrete tables contribute rows to the same partition and composite key.</summary>
        [Fact]
        public void CountsAcrossTheWholeTpcHierarchy()
        {
            using HierarchyContext context = CreateHierarchyContext();
            string sql = context.Set<Member>()
                .GroupBy(member => member.Team)
                .Select(group => group.OrderByDescending(member => member.Score).First())
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Contains("SELECT COUNT(*) FROM (", sql);
            Assert.Contains("UNION ALL", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Team\" = \"\\w+\"[.]\"Team\"", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Score\" > \"\\w+\"[.]\"Score\"", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Code\" <= \"\\w+\"[.]\"Code\"", sql);
        }

        /// <summary>A duplicated input cannot be ranked by its original primary key alone.</summary>
        [Fact]
        public void DoesNotAssumeAnArbitraryUnionHasDistinctKeys()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Concat(context.Customers)
                .GroupBy(customer => customer.City)
                .Select(group => group.OrderBy(customer => customer.Id).First())
                .ToQueryString();

            Assert.Contains("ROW_NUMBER", sql);
            Assert.DoesNotContain("oe_rank_", sql);
        }

        /// <summary>Without a key there is no safe way to break ties by counting preceding rows.</summary>
        [Fact]
        public void DoesNotInventAnIdentityForKeylessRows()
        {
            using HierarchyContext context = CreateHierarchyContext();
            string sql = context.Set<ScoreRow>()
                .GroupBy(row => row.Team)
                .Select(group => group.OrderBy(row => row.Score).First())
                .ToQueryString();

            Assert.Contains("ROW_NUMBER", sql);
            Assert.DoesNotContain("oe_rank_", sql);
        }

        /// <summary>A projected key survives a to-one join used to compute a grouping expression.</summary>
        [Fact]
        public void CountsDerivedRowsByProjectedKey()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Orders
                .GroupBy(order => order.Customer.Name.Substring(0, 1))
                .Select(group => new { group.Key, Orders = group.OrderBy(order => order.Id).Skip(1).Take(2) })
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Contains("SELECT COUNT(*) FROM (", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" <= \"\\w+\"[.]\"Id\"", sql);
        }

        /// <summary>The subquery filter must refer to the candidate and keep its local alias.</summary>
        [Fact]
        public void CorrelatedFilterCountsOnlyMatchingCandidates()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers
                .Include(customer => customer.Orders
                    .Where(order => context.Customers.Count(other => other.Id != order.Id) > 1)
                    .OrderBy(order => order.Id).Take(2))
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Matches("\"c\\d*\"[.]\"Id\" <> \"oe_rank_\\w+\"[.]\"Id\"", sql);
        }

        /// <summary>Ordering by an expression cannot change the rank of a singleton partition.</summary>
        [Fact]
        public void AcceptsComputedOrderingWithinACompleteKey()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers
                .SelectMany(customer => context.Customers
                    .Where(other => other.Id == customer.Id)
                    .OrderBy(other => other.Name + other.City).Take(2))
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Contains("SELECT COUNT(*) FROM", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" = \"\\w+\"[.]\"Id\"", sql);
        }

        private static ECommerceTestContext CreateContext()
        {
            DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
                .UseOpenEdge("DSN=Offline").Options;
            return new ECommerceTestContext(options);
        }

        private static HierarchyContext CreateHierarchyContext()
        {
            DbContextOptions<HierarchyContext> options = new DbContextOptionsBuilder<HierarchyContext>()
                .UseOpenEdge("DSN=Offline").Options;
            return new HierarchyContext(options);
        }

        private sealed class HierarchyContext(DbContextOptions<HierarchyContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Member>().UseTpcMappingStrategy().ToTable("Members");
                modelBuilder.Entity<Member>().HasKey(member => new { member.Code, member.Team });
                modelBuilder.Entity<Guest>().ToTable("Guests");
                modelBuilder.Entity<ScoreRow>().HasNoKey();
            }
        }

        private class Member
        {
            public int Team { get; set; }
            public int Code { get; set; }
            public int Score { get; set; }
        }

        private sealed class Guest : Member;

        private sealed class ScoreRow
        {
            public int Team { get; set; }
            public int Score { get; set; }
        }
    }
}
