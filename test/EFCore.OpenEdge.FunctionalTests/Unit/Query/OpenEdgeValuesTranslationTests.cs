using System.Data.Common;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>
    /// Exercises translation of inline and parameterized collections without a database connection.
    /// </summary>
    public sealed class OpenEdgeValuesTranslationTests
    {
        /// <summary>
        /// A filtered count observes duplicate values and requires one single-row source per element.
        /// </summary>
        [Fact]
        public void InlineCollectionPreservesDuplicates()
        {
            using ECommerceTestContext context = CreateContext();

            string sql = context.Customers
                .Where(customer => new[] { 2, 777, 777 }.Count(value => value > customer.Id) == 2)
                .Select(customer => customer.Id)
                .ToQueryString();

            Assert.Contains("AS \"Value\" FROM SYSPROGRESS.SYSCALCTABLE" +
                " UNION ALL SELECT 777 FROM SYSPROGRESS.SYSCALCTABLE" +
                " UNION ALL SELECT 777 FROM SYSPROGRESS.SYSCALCTABLE", sql);
            Assert.DoesNotContain("VALUES", sql);
        }

        /// <summary>
        /// Indexed access keeps the synthetic ordinal beside its corresponding value.
        /// </summary>
        [Fact]
        public void IndexedCollectionProjectsOrdinals()
        {
            using ECommerceTestContext context = CreateContext();

            string sql = context.Customers
                .Where(customer => new[] { 17, 23, 11 }[customer.Id] == 23)
                .Select(customer => customer.Id)
                .ToQueryString();

            Assert.Contains("SELECT 0 AS \"_ord\", ", sql);
            Assert.Contains("AS \"Value\" FROM SYSPROGRESS.SYSCALCTABLE", sql);
            Assert.Contains("UNION ALL SELECT 1, 23 FROM SYSPROGRESS.SYSCALCTABLE", sql);
            Assert.Contains("UNION ALL SELECT 2, 11 FROM SYSPROGRESS.SYSCALCTABLE", sql);
            Assert.Contains("\"_ord\" = ", sql);
            Assert.DoesNotContain("OFFSET", sql);
        }

        /// <summary>
        /// OpenEdge requires an explicit type for NULL even in later branches of a union.
        /// </summary>
        [Fact]
        public void NullableCollectionProjectsTypedNull()
        {
            using ECommerceTestContext context = CreateContext();

            string sql = context.Customers
                .Where(customer => new int?[] { 7, null, 11 }.Count(value => value > customer.Id) == 1)
                .Select(customer => customer.Id)
                .ToQueryString();

            Assert.Contains("UNION ALL SELECT CAST(NULL AS ", sql);
        }

        /// <summary>
        /// The driver rejects parameter markers in SELECT lists. EF must escape the current
        /// collection on every execution, including repeated uses of the same compiled query.
        /// </summary>
        [Fact]
        public void CapturedCollectionEscapesCurrentElementsOnEachExecution()
        {
            using ECommerceTestContext context = CreateContext();
            string[] names = ["O'Neil", "Sam"];
            IQueryable<int> query = context.Customers
                .Where(customer => names.Count(name => name == customer.Name) == 1)
                .Select(customer => customer.Id);

            using DbCommand first = query.CreateDbCommand();
            names = ["D'Angelo", "Sam"];
            using DbCommand second = query.CreateDbCommand();

            Assert.Empty(first.Parameters);
            Assert.Empty(second.Parameters);
            Assert.Contains("'O''Neil'", first.CommandText);
            Assert.DoesNotContain("'O''Neil'", second.CommandText);
            Assert.Contains("'D''Angelo'", second.CommandText);
            Assert.Contains("UNION ALL SELECT", second.CommandText);
        }

        private static ECommerceTestContext CreateContext()
        {
            DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
                .UseOpenEdge("DSN=TranslationTests", "PUB")
                .Options;

            return new ECommerceTestContext(options);
        }
    }
}
