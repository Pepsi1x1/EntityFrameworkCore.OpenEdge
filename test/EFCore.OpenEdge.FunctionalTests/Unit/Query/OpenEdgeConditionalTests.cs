using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks expression contexts that require scalar Boolean values.</summary>
    public sealed class OpenEdgeConditionalTests
    {
        /// <summary>DefaultIfEmpty uses a left join with a constant condition.</summary>
        [Fact]
        public void DefaultIfEmptyUsesAnUnconditionalJoinPredicate()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Where(customer => customer.Id < 1)
                .Select(customer => customer.Age).DefaultIfEmpty().ToQueryString();

            Assert.Contains("LEFT JOIN", sql);
            Assert.Contains(" ON 1 = 1", sql);
        }

        /// <summary>A second join requires an explicit reference to the optional input, including its null values.</summary>
        [Fact]
        public void DefaultIfEmptyBeforeACollectionJoinReferencesTheOptionalTable()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Where(customer => customer.City == "Seattle").DefaultIfEmpty()
                .Select(customer => new { customer.Id, Orders = customer.Orders.ToList() }).ToQueryString();

            Assert.Contains("LEFT JOIN", sql);
            Assert.DoesNotContain(" ON 1 = 1", sql);
            Assert.Matches("ON (\"\\w+\"[.]\"\\w+\") IS NULL OR \\1 IS NOT NULL", sql);
        }

        /// <summary>A BIT column used as a join condition needs an explicit comparison.</summary>
        [Fact]
        public void BooleanJoinKeyUsesAPredicate()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Join(context.Orders,
                customer => customer.IsActive, order => true,
                (customer, order) => new { customer.Id, OrderId = order.Id }).ToQueryString();

            Assert.Contains(" ON \"c\".\"IsActive\" = 1", sql);
        }

        /// <summary>Both branches of a conditional can return a SQL predicate.</summary>
        [Fact]
        public void ProjectsPredicatesOnBothBranches()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers
                .Select(customer => customer.Id > 10 ? customer.Name.StartsWith("A") : customer.Id == 1)
                .ToQueryString();

            Assert.Matches(@"THEN CASE\s+WHEN [^\r\n]* LIKE ", sql);
            Assert.Matches(@"ELSE CASE\s+WHEN [^\r\n]* = 1 THEN 1", sql);
        }

        /// <summary>A guarded scalar lookup should occur once in a search condition.</summary>
        [Fact]
        public void EvaluatesGuardedScalarOnceInAFilter()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Where(customer => customer.IsActive
                    ? context.Orders.Where(order => order.Id == customer.Id)
                        .OrderBy(order => order.Id).Select(order => order.Status).FirstOrDefault() == "Pending"
                    : false)
                .Select(customer => customer.Id).ToQueryString();

            Assert.DoesNotContain("WHERE CASE", sql);
            Assert.Contains("\"IsActive\" = 1 AND", sql);
            Assert.Equal(1, sql.Split("FETCH FIRST 1 ROWS ONLY").Length - 1);
        }

        /// <summary>A true fallback cannot be replaced by a conjunction.</summary>
        [Fact]
        public void PreservesTrueFallbackInAFilter()
        {
            using ECommerceTestContext context = CreateContext();
            string sql = context.Customers.Where(customer => customer.IsActive
                    ? context.Orders.Where(order => order.Id == customer.Id)
                        .OrderBy(order => order.Id).Select(order => order.Status).FirstOrDefault() == "Pending"
                    : true)
                .Select(customer => customer.Id).ToQueryString();

            Assert.Contains("WHERE CASE", sql);
            Assert.Contains("ELSE 1", sql);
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
