using System;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Query
{
    /// <summary>
    /// Checks translation and ODBC materialization against real OpenEdge values.
    /// </summary>
    public sealed class OpenEdgeExpressionTests : ECommerceTestBase
    {
        /// <summary>An unordered page limits the number of writes even when the engine decorrelates the key query.</summary>
        [Fact]
        public void UnorderedPagesBoundBothBulkUpdatesAndDeletes()
        {
            using ECommerceTestContext context = base.CreateContext();
            int updated = context.Customers.Where(customer => customer.Id >= 3).Take(4)
                .ExecuteUpdate(setters => setters.SetProperty(customer => customer.Age, 88));
            Assert.Equal(4, updated);
            Assert.Equal(4, context.Customers.Count(customer => customer.Age == 88));

            int deleted = context.Customers.Where(customer => customer.Id >= 7).Skip(2).Take(1).ExecuteDelete();
            Assert.Equal(1, deleted);
            Assert.Equal(9, context.Customers.Count());
        }

        /// <summary>A missing scalar Boolean must fall back to the predicate for that customer.</summary>
        [Fact]
        public void MissingScalarBooleanFallsBackToAComparison()
        {
            using ECommerceTestContext context = base.CreateContext();
            int[] selected = context.Customers
                .Where(customer => context.Customers.Where(other => other.Id == -customer.Id)
                    .Select(other => (bool?)other.IsActive).FirstOrDefault() ?? (customer.Id < 2 || customer.Id > 9))
                .OrderBy(customer => customer.Id).Select(customer => customer.Id).ToArray();

            Assert.Equal(new[] { 1, 10 }, selected);
        }

        /// <summary>Only keys inside the ordered page may be modified by a bulk update.</summary>
        [Fact]
        public void BulkUpdateRestrictsWritesToTheSelectedPage()
        {
            using ECommerceTestContext context = base.CreateContext();
            int[] before = context.Customers.OrderBy(customer => customer.Id)
                .Select(customer => customer.Age).ToArray();

            int updated = context.Customers.Where(customer => customer.Id >= 3)
                .OrderByDescending(customer => customer.Id).Skip(2).Take(3)
                .ExecuteUpdate(setters => setters.SetProperty(customer => customer.Age, customer => customer.Age + 1));

            Assert.Equal(3, updated);
            int[] after = context.Customers.OrderBy(customer => customer.Id)
                .Select(customer => customer.Age).ToArray();
            Assert.Equal(before.Select((age, index) => index is >= 5 and <= 7 ? age + 1 : age), after);
        }

        /// <summary>Bulk DML must reuse the filters translated by the query pipeline.</summary>
        [Fact]
        public void BulkOperationsFilterAndModifyOnlyMatchingRows()
        {
            using ECommerceTestContext context = base.CreateContext();
            int minimumId = 9;

            int updated = context.Customers.Where(customer => customer.Id >= minimumId)
                .ExecuteUpdate(setters => setters.SetProperty(customer => customer.Age, customer => customer.Age + 1));
            int sum = context.Customers.Sum(customer => customer.Age);
            int deleted = context.Customers.Where(customer => customer.Id == minimumId).ExecuteDelete();

            Assert.Equal(2, updated);
            Assert.Equal(348, sum);
            Assert.Equal(1, deleted);
            Assert.False(context.Customers.Any(customer => customer.Id == minimumId));
        }

        /// <summary>Numeric method calls preserve the CLR type after an OpenEdge calculation.</summary>
        [Fact]
        public void MathematicalFunctionsCanFilterAndProject()
        {
            using ECommerceTestContext context = base.CreateContext();

            decimal rounded = context.Products
                .Where(product => Math.Floor(product.Price) == 29m)
                .Select(product => Math.Ceiling(product.Price))
                .Single();
            double angle = context.Customers
                .Where(customer => Math.Abs(customer.Age - 26) == 1 && Math.Sqrt(customer.Age) == 5)
                .Select(customer => Math.Atan2(customer.Id, 1))
                .Single();

            Assert.Equal(30m, rounded);
            Assert.Equal(Math.Atan2(2, 1), angle, 8);
        }

        /// <summary>Integer division truncates towards zero, and MOD has a 64-bit wire result.</summary>
        [Fact]
        public void IntegerArithmeticMatchesClrDivisionAndRemainder()
        {
            using ECommerceTestContext context = base.CreateContext();

            int[] results = context.Customers
                .Where(customer => customer.Id % 2 == 0 && -customer.Age / 10 == -2)
                .OrderBy(customer => customer.Id)
                .Select(customer => -customer.Age % 10)
                .ToArray();

            Assert.Equal(new[] { -5, -8, -9, -7 }, results);
        }

        /// <summary>OpenEdge returns DECIMAL for integral sums unless explicitly cast.</summary>
        [Fact]
        public void IntegerAggregatesUseTheRequestedReaderWidth()
        {
            using ECommerceTestContext context = base.CreateContext();

            int sum = context.Customers.Sum(customer => customer.Age);
            long longSum = context.Customers.Sum(customer => (long)customer.Age * 10000000L);
            long empty = context.Customers.Where(customer => customer.Id < 0).Sum(customer => (long)customer.Age);
            decimal total = context.Products.Sum(product => product.Price);
            double average = context.Customers.Average(customer => customer.Age);

            Assert.Equal(346, sum);
            Assert.Equal(3460000000L, longSum);
            Assert.Equal(0L, empty);
            Assert.Equal(2239.90m, total);
            Assert.Equal(34.6, average, 5);
        }

        /// <summary>Each entry in a captured collection must bind in SQL order.</summary>
        [Fact]
        public void CapturedCollectionTranslatesToMembershipPredicate()
        {
            using ECommerceTestContext context = base.CreateContext();
            int[] selected = { 5, 7, 9 };

            int[] ids = context.Customers
                .Where(customer => selected.Contains(customer.Id))
                .OrderBy(customer => customer.Id)
                .Select(customer => customer.Id)
                .ToArray();

            Assert.Equal(selected, ids);
        }

        /// <summary>Scalar quantifiers must always return exactly one row.</summary>
        [Fact]
        public void ScalarQuantifiersReturnTrueAndFalse()
        {
            using ECommerceTestContext context = base.CreateContext();

            Assert.True(context.Customers.Any(customer => customer.Age > 30));
            Assert.False(context.Customers.Any(customer => customer.Age < 0));
            Assert.True(context.Customers.All(customer => customer.Age > 0));
            Assert.False(context.Customers.All(customer => customer.IsActive));
            Assert.True(context.Customers.Select(customer => customer.Id).Contains(3));
            Assert.False(context.Customers.Select(customer => customer.Id).Contains(-1));
        }

        /// <summary>Correlated EXISTS predicates must also work as scalar projections.</summary>
        [Fact]
        public void ProjectedQuantifierDistinguishesCustomersWithoutOrders()
        {
            using ECommerceTestContext context = base.CreateContext();

            bool[] flags = context.Customers.OrderBy(customer => customer.Id)
                .Select(customer => customer.Orders.Any())
                .ToArray();

            Assert.Equal(new[] { true, true, false, true, false, true, false, false, false, true }, flags);
        }

        /// <summary>Logical operators and conditionals receive predicates on both sides.</summary>
        [Fact]
        public void BooleanExpressionsWorkInNestedFiltersAndConditionalProjections()
        {
            using ECommerceTestContext context = base.CreateContext();

            int[] ids = context.Customers
                .Where(customer => !customer.IsActive || (customer.IsActive && customer.Age < 27))
                .OrderBy(customer => customer.Id)
                .Select(customer => customer.IsActive ? customer.Id : -customer.Id)
                .ToArray();

            Assert.Equal(new[] { 2, -3, -5, -9 }, ids);
        }

        /// <summary>Projection of a SQL predicate uses the provider's integer boolean representation.</summary>
        [Fact]
        public void BooleanProjectionsPreserveLogicalAndNullChecks()
        {
            using ECommerceTestContext context = base.CreateContext();

            bool[] matches = context.Customers.OrderBy(customer => customer.Id)
                .Take(3)
                .Select(customer => !customer.IsActive || customer.Name.StartsWith("John"))
                .ToArray();

            Assert.Equal(new[] { true, false, true }, matches);
        }

        /// <summary>Captured string arguments bind as literal text even for SQL wildcard characters.</summary>
        [Theory]
        [InlineData("%", 0)]
        [InlineData("_", 0)]
        [InlineData("!", 0)]
        [InlineData("'", 0)]
        [InlineData("", 10)]
        public void CapturedPatternsAreLiteral(string pattern, int expectedCount)
        {
            using ECommerceTestContext context = base.CreateContext();

            int matches = context.Customers.Count(customer =>
                customer.Name.StartsWith(pattern) || customer.Name.Contains(pattern) || customer.Name.EndsWith(pattern));

            Assert.Equal(expectedCount, matches);
        }

        /// <summary>Captured prefix, infix and suffix operands match the requested positions.</summary>
        [Fact]
        public void CapturedSearchesRespectStringBoundaries()
        {
            using ECommerceTestContext context = base.CreateContext();
            string prefix = "Jo";
            string infix = "hn D";
            string suffix = "Doe";

            int id = context.Customers
                .Where(customer => customer.Name.StartsWith(prefix)
                    && customer.Name.Contains(infix) && customer.Name.TrimEnd().EndsWith(suffix))
                .Select(customer => customer.Id)
                .Single();

            Assert.Equal(1, id);
        }

        /// <summary>Constants use SQL LIKE escaping, including the escape character itself.</summary>
        [Fact]
        public void ConstantWildcardPatternsDoNotMatchOrdinaryNames()
        {
            using ECommerceTestContext context = base.CreateContext();

            int matches = context.Customers.Count(customer =>
                customer.Name.StartsWith("_") || customer.Name.Contains("%") || customer.Name.EndsWith("!"));

            Assert.Equal(0, matches);
        }

        /// <summary>String functions in filters must be translated and use zero-based indexes.</summary>
        [Fact]
        public void StringFunctionsAndConcatenationRunOnServer()
        {
            using ECommerceTestContext context = base.CreateContext();

            int id = context.Customers
                .Where(customer => customer.Name.ToLower().Substring(0, 4) == "john")
                .Where(customer => customer.Name.IndexOf("Doe") == 5 && customer.Name.IndexOf("x") == -1)
                .Where(customer => customer.Name.Substring(5).ToUpper() == "DOE")
                .Where(customer => customer.Name.Replace("John", "Jane") == "Jane Doe")
                .Where(customer => (" " + customer.City + " ").Trim() == "New York")
                .Select(customer => customer.Id)
                .Single();

            Assert.Equal(1, id);
        }

        /// <summary>OpenEdge reports several date parts as small integers over ODBC.</summary>
        [Fact]
        public void DatePartsMaterializeAsIntegers()
        {
            using ECommerceTestContext context = base.CreateContext();

            int[] years = context.Orders
                .Where(order => order.OrderDate.Value.DayOfWeek == DayOfWeek.Monday)
                .Select(order => order.OrderDate.Value.Year)
                .ToArray();

            Assert.Equal(new[] { 2024 }, years);
        }

        /// <summary>Each execution must inline and escape the current value in a SELECT expression.</summary>
        [Fact]
        public void CapturedProjectionArgumentsAreEscapedAndRefreshed()
        {
            using ECommerceTestContext context = base.CreateContext();
            string suffix = " O'Brien";
            IQueryable<string> query = context.Customers
                .Where(customer => customer.Id == 1)
                .Select(customer => customer.Name.TrimEnd() + suffix);

            string first = query.Single();
            suffix = " 100%";
            string second = query.Single();

            Assert.Equal("John Doe O'Brien", first);
            Assert.Equal("John Doe 100%", second);
        }

        /// <summary>Fractional addition must preserve minutes and wrap TIME at midnight.</summary>
        [Fact]
        public void TimeArithmeticWrapsAtMidnight()
        {
            using ECommerceTestContext context = base.CreateContext();
            TimeOnly time = new TimeOnly(23, 45);
            double hours = 0.5;

            TimeOnly value = context.Orders
                .Where(order => order.Id == 1)
                .Select(order => TimeOnly.FromDateTime(order.OrderDate.Value.ToDateTime(time)).AddHours(hours))
                .Where(result => result.Hour == 0)
                .Single();

            Assert.Equal(new TimeOnly(0, 15), value);
        }

        /// <summary>Date arithmetic must depend on the column so it cannot be folded locally.</summary>
        [Fact]
        public void DateArithmeticAndConversionsRunOnServer()
        {
            using ECommerceTestContext context = base.CreateContext();
            DateOnly date = new DateOnly(2025, 2, 16);
            TimeOnly time = new TimeOnly(13, 45);

            int id = context.Orders
                .Where(order => order.OrderDate.Value.AddDays(1).AddMonths(1).AddYears(1) == date)
                .Where(order => order.OrderDate.Value.ToDateTime(time).AddHours(1).Hour == 14)
                .Where(order => order.OrderDate.Value.ToDateTime(time).Minute == 45)
                .Select(order => order.Id)
                .Single();

            Assert.Equal(1, id);
        }
    }
}
