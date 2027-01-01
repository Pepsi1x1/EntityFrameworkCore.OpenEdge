using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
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

        /// <summary>A null partition stays together and null email ties must still compare the primary key.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void FirstInGroupUsesLinqNullOrdering(bool descending)
        {
            using ECommerceTestContext context = CreateContext();
            IQueryable<IGrouping<string, Customer>> groups = context.Customers.GroupBy(customer => customer.City);
            IQueryable<Customer> first = descending
                ? groups.Select(group => group.OrderByDescending(customer => customer.Email).First())
                : groups.Select(group => group.OrderBy(customer => customer.Email).First());
            string sql = first.ToQueryString();

            const string CANDIDATE = "\"oe_rank_\\w+\"[.]\"Email\"";
            const string CURRENT = "\"(?!oe_rank_)\\w+\"[.]\"Email\"";
            string nullKey = descending ? CURRENT : CANDIDATE;
            string nonNullKey = descending ? CANDIDATE : CURRENT;

            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.Contains("SELECT COUNT(*) FROM", sql);
            Assert.Contains("\"City\" IS NULL", sql);
            Assert.Matches($"{nullKey} IS NULL AND {nonNullKey} IS NOT NULL", sql);
            Assert.Matches($"{CANDIDATE} IS NULL AND {CURRENT} IS NULL", sql);
            Assert.Matches("\"oe_rank_\\w+\"[.]\"Id\" <= \"\\w+\"[.]\"Id\"", sql);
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
