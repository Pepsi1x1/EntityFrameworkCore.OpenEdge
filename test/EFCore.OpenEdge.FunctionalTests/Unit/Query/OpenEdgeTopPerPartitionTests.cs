using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks when first-per-key selection can discard duplicate rows without computing ranks.</summary>
    public sealed class OpenEdgeTopPerPartitionTests
    {
        /// <summary>Unprojected rows can multiply the same order and customer but cannot change their values.</summary>
        [Fact]
        public void CrossJoinRetainsTheFilterAndDeterminedReference()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = (from item in context.OrderItems.Where(item => item.OrderId == 17)
                          from order in context.Orders.Include(order => order.Customer)
                          select order)
                .GroupBy(order => order.Id)
                .Select(group => group.OrderBy(order => order.Id).FirstOrDefault())
                .ToQueryString();

            Assert.Contains("CROSS JOIN", sql);
            Assert.Contains("\"OrderId\" = 17", sql);
            Assert.Contains("\"Email\"", sql);
            Assert.Contains("SELECT DISTINCT", sql);
            Assert.DoesNotContain("ROW_NUMBER", sql);
            Assert.DoesNotContain("oe_rank_", sql);
        }

        /// <summary>The detail join must still exclude orders without matching items.</summary>
        [Fact]
        public void InnerJoinRetainsTheMatchingDetailRequirement()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.OrderItems
                .Join(context.Orders.Include(order => order.Customer),
                    item => item.OrderId, order => order.Id, (item, order) => order)
                .GroupBy(order => order.Id)
                .Select(group => group.OrderBy(order => order.Id).FirstOrDefault())
                .ToQueryString();

            Assert.Contains("SELECT DISTINCT", sql);
            Assert.Contains("INNER JOIN", sql);
            Assert.Matches("\"OrderId\" = \"\\w+\"[.]\"Id\"", sql);
            Assert.DoesNotContain("oe_rank_", sql);
        }

        /// <summary>A detail value that varies within an order still requires a ranked choice.</summary>
        [Fact]
        public void KeepsRankingForAnObservableDetail()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.OrderItems
                .Join(context.Orders, item => item.OrderId, order => order.Id,
                    (item, order) => new { order.Id, item.Quantity })
                .GroupBy(row => row.Id)
                .Select(group => group.OrderBy(row => row.Id).FirstOrDefault())
                .ToQueryString();

            Assert.Contains("\"Quantity\"", sql);
            Assert.Contains("oe_rank_", sql);
            Assert.DoesNotContain("SELECT DISTINCT", sql);
        }

        /// <summary>Taking more than one row makes the multiplicity observable, even for identical values.</summary>
        [Fact]
        public void KeepsRankingWhenTwoCopiesCanBeReturned()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.OrderItems
                .Join(context.Orders, item => item.OrderId, order => order.Id, (item, order) => order)
                .GroupBy(order => order.Id)
                .Select(group => group.OrderBy(order => order.Id).Take(2).ToList())
                .ToQueryString();

            Assert.Contains("oe_rank_", sql);
            Assert.Contains(" <= 2", sql);
            Assert.DoesNotContain("SELECT DISTINCT", sql);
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
