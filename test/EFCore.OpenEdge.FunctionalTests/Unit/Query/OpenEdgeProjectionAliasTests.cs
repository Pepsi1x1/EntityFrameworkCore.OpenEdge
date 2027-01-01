using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Checks column names generated at derived table boundaries.</summary>
    public sealed class OpenEdgeProjectionAliasTests
    {
        /// <summary>Long projections reserve existing short names before assigning suffixes.</summary>
        [Fact]
        public void NestedProjectionResolvesAllAliasesWithTheSamePrefix()
        {
            DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
                .UseOpenEdge("DSN=Offline")
                .Options;
            using ECommerceTestContext context = new ECommerceTestContext(options);
            string sql = context.Customers
                .Select(customer => new
                {
                    ProjectedCustomerPropertyWithALongName = customer.Id,
                    ProjectedCustomerPropertyWithALongerName = customer.Name,
                    ProjectedCustomerPropertyWithA_1 = customer.City
                })
                .Distinct()
                .OrderBy(row => row.ProjectedCustomerPropertyWithALongName)
                .Take(30)
                .Where(row => row.ProjectedCustomerPropertyWithALongName > 10)
                .ToQueryString();

            Assert.Contains("AS \"ProjectedCustomerPropertyWithA_1\"", sql);
            Assert.Contains("AS \"ProjectedCustomerPropertyWithA_2\"", sql);
            Assert.Contains("AS \"ProjectedCustomerPropertyWithA_3\"", sql);
            Assert.Contains(".\"ProjectedCustomerPropertyWithA_2\" > 10", sql);
            Assert.DoesNotContain("ProjectedCustomerPropertyWithALong", sql);
        }
    }
}
