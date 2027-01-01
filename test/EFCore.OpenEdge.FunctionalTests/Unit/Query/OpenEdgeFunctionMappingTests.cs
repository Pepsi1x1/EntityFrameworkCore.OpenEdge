using System;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Integration;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks mapped functions without opening an OpenEdge connection.</summary>
    public sealed class OpenEdgeFunctionMappingTests
    {
        /// <summary>A user-defined table function without arguments denotes a schema-qualified view.</summary>
        [Fact]
        public void ParameterlessFunctionQueriesView()
        {
            using OpenEdgeFunctionContext context = CreateContext();
            string sql = context.ActiveItems().Select(row => row.Id).ToQueryString();

            Assert.Contains("FROM \"Sales\".\"ActiveItems\" AS ", sql);
        }

        /// <summary>Entity types mapped directly to a function use the same convention.</summary>
        [Fact]
        public void EntityMappedToFunctionQueriesView()
        {
            using OpenEdgeFunctionContext context = CreateContext();
            string sql = context.Set<StorageRow>().Select(row => row.Id).ToQueryString();

            Assert.Contains("\"ActiveItems\" AS ", sql);
        }

        /// <summary>A parameterized function must retain its arguments.</summary>
        [Fact]
        public void ParameterizedFunctionRetainsCallSyntax()
        {
            using OpenEdgeFunctionContext context = CreateContext();
            string sql = context.ItemsByGroup(7).Select(row => row.Id).ToQueryString();

            Assert.Contains("FROM \"Sales\".\"ItemsByGroup\"(?)", sql);
        }

        /// <summary>Each argument filters its own view column in declaration order.</summary>
        [Fact]
        public void ViewFiltersBindAllArguments()
        {
            using OpenEdgeFunctionContext context = CreateContext();
            string sql = context.Inventory(7, "Parts").Select(row => row.Id).ToQueryString();

            Assert.Contains("FROM \"Sales\".\"WarehouseInventory\" AS ", sql);
            Assert.Contains("\"WarehouseId\" = ?", sql);
            Assert.Contains("\"Category\" = ?", sql);
        }

        /// <summary>Correlation becomes a join condition before relational query composition.</summary>
        [Fact]
        public void CorrelatedViewFilterPreservesOuterJoin()
        {
            using OpenEdgeFunctionContext context = CreateContext();
            string sql = (from item in context.ActiveItems()
                          from match in context.WarehouseItems(item.SmallInteger).DefaultIfEmpty()
                          select new { item.Id, match.Label }).ToQueryString();

            Assert.Contains("LEFT JOIN", sql);
            Assert.Contains("\"Sales\".\"WarehouseItems\" AS ", sql);
            Assert.Contains("\"WarehouseId\"", sql);
            Assert.Contains("\"SmallInteger\"", sql);
            Assert.DoesNotContain("APPLY", sql);
        }

        /// <summary>A nested scalar function can correlate the view to its outer row.</summary>
        [Fact]
        public void ComputedViewFilterPreservesOuterJoin()
        {
            using OpenEdgeFunctionContext context = CreateContext();
            string sql = (from item in context.ActiveItems()
                          from match in context.WarehouseItems(OpenEdgeFunctionContext.NextWarehouse(item.SmallInteger))
                              .DefaultIfEmpty()
                          select new { item.Id, match.Label }).ToQueryString();

            Assert.Contains("LEFT JOIN", sql);
            Assert.Contains("\"Sales\".\"WarehouseItems\" AS ", sql);
            Assert.Contains("\"Sales\".\"NextWarehouse\"(", sql);
            Assert.Contains("\"WarehouseId\"", sql);
            Assert.DoesNotContain("APPLY", sql);
        }

        /// <summary>Boolean arguments are scalar CASE expressions in the join condition.</summary>
        [Fact]
        public void BooleanViewFilterUsesJoinPredicate()
        {
            using OpenEdgeFunctionContext context = CreateContext();
            string sql = (from item in context.ActiveItems()
                          from match in context.AvailableItems(7, item.SmallInteger > 0)
                          select new { item.Id, match.Label }).ToQueryString();

            Assert.Contains("INNER JOIN", sql);
            Assert.Contains("\"Sales\".\"AvailableItems\" AS ", sql);
            Assert.Contains("\"Active\"", sql);
            Assert.Contains(" = CASE", sql);
            Assert.DoesNotContain("APPLY", sql);
        }

        /// <summary>Projected correlation keys break ties after the requested ordering.</summary>
        [Fact]
        public void OrderedViewUsesProjectedCorrelationKeyToBreakTies()
        {
            using OpenEdgeFunctionContext context = CreateContext();
            string sql = (from item in context.ActiveItems()
                          from match in context.AvailableItems(item.SmallInteger, item.SmallInteger > 0)
                          orderby match.LargeInteger descending
                          select new { match.SmallInteger, match.LargeInteger }).ToQueryString();

            Assert.Matches("ORDER BY \"[^\"]+\"\\.\"LargeInteger\" DESC, \"[^\"]+\"\\.\"SmallInteger\"", sql);
        }

        /// <summary>Partial mappings cannot silently discard arguments.</summary>
        [Fact]
        public void RejectsMissingFilterColumn()
        {
            ModelBuilder model = new ModelBuilder();
            Assert.Throws<ArgumentException>(() => model
                .HasDbFunction(typeof(OpenEdgeFunctionContext).GetMethod(nameof(OpenEdgeFunctionContext.Inventory))!)
                .HasOpenEdgeViewFilters("WarehouseId"));
        }

        /// <summary>Only user-defined table functions can opt into view filtering.</summary>
        [Fact]
        public void RejectsBuiltInViewFilters()
        {
            ModelBuilder model = new ModelBuilder();
            Assert.Throws<InvalidOperationException>(() => model
                .HasDbFunction(typeof(OpenEdgeFunctionContext).GetMethod(nameof(OpenEdgeFunctionContext.WarehouseItems))!)
                .IsBuiltIn()
                .HasOpenEdgeViewFilters("WarehouseId"));
        }

        /// <summary>Built-in functions retain call syntax even when parameterless.</summary>
        [Fact]
        public void BuiltInFunctionRetainsCallSyntax()
        {
            using OpenEdgeFunctionContext context = CreateContext();
            string sql = context.BuiltInRows().Select(row => row.Id).ToQueryString();

            Assert.Contains("BuiltInRows() AS ", sql);
        }

        /// <summary>An inner IN predicate must become a scalar before testing membership again.</summary>
        [Fact]
        public void NestedMembershipUsesScalarBoolean()
        {
            using OpenEdgeFunctionContext context = CreateContext();
            string sql = context.ActiveItems()
                .Where(row => OpenEdgeFunctionContext.IsOrIsNotABC(row.Label.Substring(0, 1)))
                .Select(row => row.Id)
                .ToQueryString();

            Assert.Contains("CASE", sql);
            Assert.Contains("IN ('A', 'B', 'C')", sql);
            Assert.Matches(@"END\)? IN \(1, 0\)", sql);
        }

        private static OpenEdgeFunctionContext CreateContext()
        {
            DbContextOptions<OpenEdgeFunctionContext> options = new DbContextOptionsBuilder<OpenEdgeFunctionContext>()
                .UseOpenEdge("DSN=Offline")
                .Options;
            return new OpenEdgeFunctionContext(options);
        }
    }
}
