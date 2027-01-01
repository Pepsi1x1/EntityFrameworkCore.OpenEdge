using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks guarded keys used to rank optional dependents in shared tables.</summary>
    public sealed class OpenEdgeGuardedRankingTests
    {
        /// <summary>All presence tests are required by the filter, even when written in a different order.</summary>
        [Fact]
        public void RequiredPresenceChecksAllowRankingByTheUnderlyingKey()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers
                .Where(customer => customer.City != null && customer.Age > 20 && customer.Email != null)
                .GroupBy(customer => customer.Age)
                .Select(group => group.OrderBy(customer =>
                    customer.Email != null && customer.City != null ? customer.Id : (int?)null).First())
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Contains("SELECT COUNT(*) FROM", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Email\" IS NOT NULL", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"City\" IS NOT NULL", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" <= \"\\w+\"[.]\"Id\"", sql);
        }

        /// <summary>Matching a presence check in one disjunct cannot establish that it holds for every row.</summary>
        [Fact]
        public void DisjunctiveFilterPreservesConditionalOrdering()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers
                .Where(customer => customer.City != null && (customer.Age > 20 || customer.Email != null))
                .GroupBy(customer => customer.Age)
                .Select(group => group.OrderBy(customer =>
                    customer.Email != null && customer.City != null ? customer.Id : (int?)null).First())
                .ToQueryString();

            Assert.Contains("CASE", sql);
            Assert.DoesNotContain("\"Id\" <=", sql);
        }

        private static ECommerceTestContext CreateContext()
        {
            DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
                .UseOpenEdge("DSN=Offline")
                .Options;
            return new ECommerceTestContext(options);
        }
    }
}
