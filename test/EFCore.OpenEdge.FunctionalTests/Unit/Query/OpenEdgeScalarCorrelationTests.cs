using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks that scalar queries correlate through a visible, projected key.</summary>
    public sealed class OpenEdgeScalarCorrelationTests
    {
        /// <summary>Keep local filtering before DISTINCT and apply the projected key before ordering and paging.</summary>
        [Fact]
        public void DistinctLiftsOnlyTheOuterKey()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Select(customer => customer.Orders
                .Where(order => order.Id > 4)
                .Distinct()
                .OrderBy(order => order.Id)
                .Select(order => order.Status)
                .FirstOrDefault())
                .ToQueryString();

            Assert.Contains("SELECT DISTINCT", sql);
            Assert.Matches("\"Id\" > 4\\s+\\) AS \"(?<alias>\\w+)\"\\s+WHERE \"c\"[.]\"Id\" = \"\\k<alias>\"[.]\"CustomerId\"\\s+ORDER BY", sql);
            Assert.Contains("FETCH FIRST 1 ROWS ONLY", sql);
        }

        /// <summary>Counting concatenated rows still requires both branches, with a common correlation column.</summary>
        [Fact]
        public void ConcatKeepsAllRowsBeforeCounting()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Select(customer => customer.Orders.Concat(customer.Orders).Count())
                .ToQueryString();

            Assert.Contains("COUNT(*)", sql);
            Assert.Contains("UNION ALL", sql);
            Assert.Matches("\\) AS \"(?<alias>\\w+)\"\\s+WHERE \"c\"[.]\"Id\" = \"\\k<alias>\"[.]\"(?:oe_correlation|CustomerId)\"", sql);
            Assert.DoesNotContain("SELECT DISTINCT", sql);
        }

        /// <summary>A duplicate-eliminating set must retain its original columns.</summary>
        [Fact]
        public void UnionUsesAnExistingKeyAtTheSamePosition()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Select(customer => customer.Orders
                    .Where(order => order.Id < 3)
                    .Union(customer.Orders.Where(order => order.Id > 7)).Count())
                .ToQueryString();

            Assert.Contains("\"Id\" < 3", sql);
            Assert.Contains("\"Id\" > 7", sql);
            Assert.Contains("UNION", sql);
            Assert.DoesNotContain("UNION ALL", sql);
            Assert.DoesNotContain("oe_correlation", sql);
            Assert.Matches("\\) AS \"(?<alias>\\w+)\"\\s+WHERE \"c\"[.]\"Id\" = \"\\k<alias>\"[.]\"CustomerId\"", sql);
        }

        /// <summary>Two identical full-key arms cannot create any new rows in a UNION.</summary>
        [Fact]
        public void IdenticalFullKeyUnionCountsTheUnderlyingTableOnce()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Select(customer => customer.Orders.Union(customer.Orders).Count())
                .ToQueryString();

            Assert.Contains("COUNT(*)", sql);
            Assert.DoesNotContain("UNION", sql);
            Assert.Matches("WHERE \"c\"[.]\"Id\" = \"\\w+\"[.]\"CustomerId\"", sql);
        }

        /// <summary>Identical arms can still contain duplicates when they do not project the primary key.</summary>
        [Fact]
        public void UnionWithoutTheKeyStillEliminatesDuplicates()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Select(customer => customer.Orders
                    .Select(order => new { order.CustomerId, order.Status })
                    .Union(customer.Orders.Select(order => new { order.CustomerId, order.Status })).Count())
                .ToQueryString();

            Assert.Contains("UNION", sql);
            Assert.DoesNotContain("UNION ALL", sql);
        }

        /// <summary>All correlation terms must survive across both union arms.</summary>
        [Fact]
        public void UnionCorrelatesUsingBothProjectedColumns()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Select(customer => customer.Orders
                    .Where(order => order.Id == customer.Age && order.TotalAmount > 3)
                    .Union(customer.Orders.Where(order => order.Id == customer.Age && order.TotalAmount < 2)).Count())
                .ToQueryString();

            Assert.Contains("UNION", sql);
            Assert.Matches("\\) AS \"(?<alias>\\w+)\"\\s+WHERE \"c\"[.]\"Id\" = \"\\k<alias>\"[.]\"CustomerId\" AND \"\\k<alias>\"[.]\"Id\" = \"c\"[.]\"Age\"", sql);
        }

        /// <summary>Move an inner-joined key filter into the scalar WHERE before ordering and limiting.</summary>
        [Fact]
        public void JoinsThroughAnExtraProjectedCorrelationColumn()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Select(customer => customer.Orders
                    .Join(customer.Orders, left => left.Id, right => right.Id, (left, right) => left)
                    .OrderBy(order => order.Id).Select(order => order.Status).FirstOrDefault())
                .ToQueryString();

            Assert.Contains("INNER JOIN", sql);
            Assert.Contains("AS \"oe_correlation\"", sql);
            Assert.Matches("WHERE \"c\"[.]\"Id\" = \"\\w+\"[.]\"oe_correlation\"", sql);
            Assert.Contains("FETCH FIRST 1 ROWS ONLY", sql);
        }

        /// <summary>Filtering after a per-customer limit would incorrectly page all orders together.</summary>
        [Fact]
        public void LeavesCorrelationBeforeAnInnerLimit()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Select(customer => customer.Orders
                .OrderBy(order => order.Id).Take(2).Count())
                .ToQueryString();

            Assert.Matches("WHERE \"c\"[.]\"Id\" = \"\\w+\"[.]\"CustomerId\"\\s+ORDER BY", sql);
            Assert.Contains("FETCH FIRST 2 ROWS ONLY", sql);
        }

        /// <summary>Multiple external references require a different rewrite and must stay together.</summary>
        [Fact]
        public void DoesNotPartiallyMoveCorrelatedFilters()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Select(customer => customer.Orders
                .Where(order => order.Id > customer.Age)
                .Distinct()
                .OrderBy(order => order.Id)
                .Select(order => order.Status)
                .FirstOrDefault())
                .ToQueryString();

            Assert.Matches("WHERE \"c\"[.]\"Id\" = \"\\w+\"[.]\"CustomerId\" AND \"\\w+\"[.]\"Id\" > \"c\"[.]\"Age\"", sql);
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
