using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks translations of EF's partitioned paging on a keyed OpenEdge table.</summary>
    public sealed class OpenEdgePartitionedPagingTests
    {
        /// <summary>Filtered includes rank only matching orders and break price ties by key.</summary>
        [Fact]
        public void FilteredIncludeCountsRowsWithinEachCustomer()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers
                .Include(customer => customer.Orders.Where(order => order.Id > 2)
                    .OrderByDescending(order => order.TotalAmount).Skip(1).Take(2))
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Contains("SELECT COUNT(*) FROM", sql);
            Assert.Contains("\"oe_rank_o\".\"Id\" > 2", sql);
            Assert.Contains("\"oe_rank_o\".\"CustomerId\" = \"o\".\"CustomerId\"", sql);
            Assert.Contains("\"oe_rank_o\".\"TotalAmount\" > \"o\".\"TotalAmount\"", sql);
            Assert.Contains("\"oe_rank_o\".\"Id\" <= \"o\".\"Id\"", sql);
        }

        /// <summary>A nullable partition and ordering require null-aware comparisons.</summary>
        [Fact]
        public void FirstInGroupIncludesNullPartitionAndSortsNullsLast()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.GroupBy(customer => customer.City)
                .Select(group => group.OrderBy(customer => customer.Email).First())
                .ToQueryString();

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Contains("SELECT COUNT(*) FROM", sql);
            Assert.Contains("\"City\" IS NULL", sql);
            Assert.Contains("\"Email\" IS NOT NULL", sql);
            Assert.Contains("\"Email\" IS NULL", sql);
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
