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
            Assert.DoesNotContain("oe_current_", sql);
        }

        /// <summary>Each concrete row competes with both types, including peers with a null parent.</summary>
        [Fact]
        public void RanksNullablePartitionsInsideBothConcreteBranches()
        {
            using HierarchyContext context = CreateHierarchyContext();
            string sql = context.Set<Member>()
                .GroupBy(member => new { member.ParentCode, member.Team })
                .Select(bucket => bucket.OrderBy(member => member.Code).First())
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            string[] sections = sql.Split("SELECT COUNT(*)");
            Assert.Collection(sections.Skip(1),
                section => AssertFullUnion(section, "oe_current_left"),
                section => AssertFullUnion(section, "oe_current_right"));

            static void AssertFullUnion(string section, string branch)
            {
                Assert.Matches("(?s)FROM \\(.*?Members.*?UNION ALL.*?Guests.*?WHERE", section);
                Assert.Contains($"\"{branch}\".\"ParentCode\" IS NULL", section);
                Assert.Matches($"\"oe_rank_\\w+\"[.]\"Code\" <= \"{branch}\"[.]\"Code\"", section);
                Assert.Matches($"\"oe_rank_\\w+\"[.]\"Team\" = \"{branch}\"[.]\"Team\"", section);
            }
        }

        /// <summary>Retain the original filtered union when ranking needs the outer filter.</summary>
        [Fact]
        public void PreservesFilteredUnionRank()
        {
            using HierarchyContext context = CreateHierarchyContext();
            string sql = context.Set<Member>()
                .Where(member => member.Score > 5)
                .GroupBy(member => member.ParentCode)
                .Select(bucket => bucket.OrderBy(member => member.Code).First())
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.DoesNotContain("oe_current_", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Score\" > 5", sql);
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

        /// <summary>A grouped left join exposes its complete key through the projected aliases.</summary>
        [Fact]
        public void RanksGroupedResultsByTheirProjectedKey()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = (
                from customer in context.Customers
                join totals in context.Orders
                    .GroupBy(order => new { order.CustomerId, order.Status })
                    .Select(bucket => new { Buyer = bucket.Key.CustomerId, State = bucket.Key.Status, Count = bucket.Count() })
                    on customer.Id equals totals.Buyer into matches
                from totals in matches.DefaultIfEmpty()
                group new { customer, totals } by customer.Id into rows
                select new { rows.Key, First = rows.Select(row => row.totals).FirstOrDefault() })
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Buyer\" = \"\\w+\"[.]\"Buyer\"", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"State\" IS NULL", sql);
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

        /// <summary>OpenEdge must apply the outer page before an ordinary inner join multiplies its rows.</summary>
        [Fact]
        public void RanksOrderedParentsBeforeAnInnerJoin()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers
                .Where(customer => customer.Age > 18)
                .OrderByDescending(customer => customer.Id).Skip(1).Take(2)
                .Join(context.Orders, customer => customer.Id, order => order.CustomerId, (customer, order) => order.Id)
                .ToQueryString();

            Assert.DoesNotContain("FETCH", sql);
            Assert.DoesNotContain("OFFSET", sql);
            Assert.Contains("INNER JOIN", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Age\" > 18", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" >= \"\\w+\"[.]\"Id\"", sql);
            Assert.Contains("\"oe_position\" > 1", sql);
            Assert.Contains("\"oe_position\" <= 3", sql);
        }

        /// <summary>Do not impose a key-based order when the parent's requested ordering admits ties.</summary>
        [Fact]
        public void LeavesNonUniqueParentOrderingIntact()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.OrderBy(customer => customer.Age).Take(2)
                .Join(context.Orders, customer => customer.Id, order => order.CustomerId, (customer, order) => order.Id)
                .ToQueryString();

            Assert.Contains("FETCH FIRST 2 ROWS ONLY", sql);
            Assert.DoesNotContain("oe_position", sql);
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
            public string? ParentCode { get; set; }
            public bool IsActive { get; set; }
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
