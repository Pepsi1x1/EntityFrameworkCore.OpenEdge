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
