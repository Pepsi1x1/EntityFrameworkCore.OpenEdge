using System.Data.Common;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks the projection shape and ordering positions in SQL passed to ODBC.</summary>
    public sealed class OpenEdgeOrderingTests
    {
        /// <summary>OpenEdge cannot evaluate IS NOT NULL directly in an ORDER BY clause.</summary>
        [Fact]
        public void ProjectsPredicatesBeforeSorting()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers
                .OrderByDescending(customer => customer.City != null)
                .ThenBy(customer => customer.Id)
                .Select(customer => customer.Id)
                .ToQueryString();

            Assert.Contains("CASE WHEN \"c\".\"City\" IS NOT NULL THEN 1 ELSE 0 END", sql);
            Assert.Contains("ORDER BY 2 DESC, \"c\".\"Id\"", sql);
        }

        /// <summary>Moving an aggregate to the projection must preserve direction, secondary ordering and parameter values.</summary>
        [Fact]
        public void OrdersByTrailingScalarAndReevaluatesCapturedParameters()
        {
            using ECommerceTestContext context = CreateContext();
            int threshold = 8;
            IQueryable<int> query = context.Customers
                .OrderByDescending(customer => customer.Orders.Count(order => order.Id > threshold))
                .ThenBy(customer => customer.Name)
                .Select(customer => customer.Id);

            using DbCommand first = query.CreateDbCommand();
            Assert.Contains("AS \"oe_order_1\"", first.CommandText);
            Assert.Contains("ORDER BY 2 DESC, \"c\".\"Name\"", first.CommandText);
            Assert.Contains("\"Id\" > 8", first.CommandText);
            Assert.DoesNotContain("?", first.CommandText);

            threshold = 11;
            using DbCommand second = query.CreateDbCommand();
            Assert.Contains("\"Id\" > 11", second.CommandText);
            Assert.DoesNotContain("\"Id\" > 8", second.CommandText);
        }

        /// <summary>The provider-owned alias must not shadow a name supplied by the query.</summary>
        [Fact]
        public void AvoidsAliasesAlreadyInTheProjection()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers
                .OrderBy(customer => customer.Orders.LongCount())
                .Select(customer => new { OE_ORDER_2 = customer.Id, customer.Name })
                .ToQueryString();

            Assert.Contains("AS \"OE_ORDER_2\"", sql);
            Assert.Contains("AS \"oe_order_3\"", sql);
            Assert.Contains("ORDER BY 3", sql);
        }

        /// <summary>DISTINCT must operate on exactly the visible columns.</summary>
        [Fact]
        public void ReusesProjectedAggregateForDistinctRows()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers
                .Select(customer => new { customer.City, Total = customer.Orders.Count() })
                .Distinct()
                .OrderBy(row => row.Total)
                .ToQueryString();

            Assert.Contains("SELECT DISTINCT", sql);
            Assert.DoesNotContain("oe_order_", sql);
            Assert.DoesNotContain("ORDER BY (", sql);
        }

        /// <summary>A page nested inside a further filter can sort on a local projection.</summary>
        [Fact]
        public void UsesLocalPositionsInsideDerivedPages()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers
                .OrderBy(customer => customer.Orders.Count()).Take(2)
                .Where(customer => customer.Id > 3)
                .Select(customer => customer.Id)
                .ToQueryString();

            Assert.Matches("ORDER BY [0-9]+\\s+FETCH FIRST 2 ROWS ONLY", sql);
            Assert.DoesNotContain("ORDER BY (", sql);
        }

        /// <summary>Scalar and set operands cannot acquire another result column.</summary>
        [Fact]
        public void KeepsSubqueryAndSetOperandArity()
        {
            using ECommerceTestContext context = CreateContext();
            string scalar = context.Customers
                .Select(customer => customer.Orders.OrderBy(order => order.OrderItems.Count)
                    .Select(order => order.Id).FirstOrDefault())
                .ToQueryString();
            IQueryable<int> page = context.Customers.OrderBy(customer => customer.Orders.Count())
                .Take(2).Select(customer => customer.Id);
            string set = page.Concat(context.Customers.Select(customer => customer.Id)).ToQueryString();
            string membership = context.Orders.Where(order => page.Contains(order.CustomerId)).ToQueryString();

            Assert.Contains("COUNT(", scalar);
            Assert.Contains("UNION ALL", set);
            Assert.Contains("COUNT(", membership);
            Assert.DoesNotContain("oe_order_", scalar);
            Assert.DoesNotContain("oe_order_", set);
            Assert.DoesNotContain("oe_order_", membership);
        }

        /// <summary>A constant ordering carries no ordering information and needs no dummy subquery.</summary>
        [Fact]
        public void RemovesConstantOrderingBeforeOffset()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.OrderBy(customer => 1).Skip(1)
                .Select(customer => customer.Id).ToQueryString();

            Assert.Contains("OFFSET 1 ROWS", sql);
            Assert.DoesNotContain("ORDER BY", sql);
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
