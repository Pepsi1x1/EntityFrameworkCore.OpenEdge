using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks expression contexts that require scalar Boolean values.</summary>
    public sealed class OpenEdgeConditionalTests
    {
        /// <summary>Both branches of a conditional can return a SQL predicate.</summary>
        [Fact]
        public void ProjectsPredicatesOnBothBranches()
        {
            DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
                .UseOpenEdge("DSN=Offline")
                .Options;
            using ECommerceTestContext context = new ECommerceTestContext(options);
            string sql = context.Customers
                .Select(customer => customer.Id > 10 ? customer.Name.StartsWith("A") : customer.Id == 1)
                .ToQueryString();

            Assert.Matches(@"THEN CASE\s+WHEN [^\r\n]* LIKE ", sql);
            Assert.Matches(@"ELSE CASE\s+WHEN [^\r\n]* = 1 THEN 1", sql);
        }
    }
}
