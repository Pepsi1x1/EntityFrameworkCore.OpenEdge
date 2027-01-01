using System;
using System.Linq;
using System.Threading.Tasks;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration
{
    /// <summary>Checks how EF materializes OpenEdge result columns through the ODBC reader.</summary>
    [Collection("OpenEdge database")]
    public sealed class OpenEdgeIntegerReadTests : OpenEdgeTestBase
    {
        /// <summary>Invalid character data in a key must report the actual field type for both tracking modes.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task ReportsTextInIntegerKeyAsync(bool tracking)
        {
            const string SQL = """
                SELECT CAST('Chai' AS VARCHAR(10)) AS "Id", 'Tea' AS "Name", 'Leaf' AS "Description"
                FROM SYSPROGRESS.SYSCALCTABLE
                """;
            DbContextOptions<ECommerceTestContext> options = base.CreateOptionsBuilder<ECommerceTestContext>()
                .EnableDetailedErrors()
                .Options;
            await using ECommerceTestContext context = new ECommerceTestContext(options);
            IQueryable<Category> query = context.Categories.FromSqlRaw(SQL);
            if (!tracking)
            {
                query = query.AsNoTracking();
            }

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());

            string expected = CoreStrings.ErrorMaterializingPropertyInvalidCast(
                nameof(Category), nameof(Category.Id), typeof(int), typeof(string));
            Assert.Equal(expected, error.Message);
            Assert.IsType<InvalidCastException>(error.InnerException);
        }
    }
}
