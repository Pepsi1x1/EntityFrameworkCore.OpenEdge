using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query
{
    /// <summary>Checks for fixed-width padding when OpenEdge combines string literals.</summary>
    public sealed class StringProjectionTests : ECommerceTestBase
    {
        /// <summary>CASE preserves the exact value of the shorter branch.</summary>
        [Fact]
        public async Task ConditionalDoesNotPadStringsAsync()
        {
            await using ECommerceTestContext context = base.CreateContext();
            string[] values = await context.Customers
                .Select(customer => customer.IsActive ? "Kiwi" : "Eagle")
                .Distinct()
                .ToArrayAsync();

            Assert.Contains("Kiwi", values);
            Assert.All(values, value => Assert.True(value is "Kiwi" or "Eagle"));
        }

        /// <summary>UNION ALL preserves intended trailing spaces without adding new ones.</summary>
        [Fact]
        public async Task SetOperationPreservesSignificantTrailingSpaceAsync()
        {
            await using ECommerceTestContext context = base.CreateContext();
            IQueryable<string> first = context.Customers.Select(customer => "A ");
            IQueryable<string> second = context.Customers.Select(customer => "Longer");

            string[] values = await first.Concat(second).ToArrayAsync();

            Assert.Contains("A ", values);
            Assert.Contains("Longer", values);
            Assert.All(values, value => Assert.True(value is "A " or "Longer"));
        }
    }
}
