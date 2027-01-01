#nullable enable

using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Exercises composition over bounded primitive arrays without connecting to a database.</summary>
public sealed class OpenEdgeBoundedPrimitiveCollectionTests
{
    /// <summary>The predicate uses the typed value at the current ordinal.</summary>
    [Fact]
    public void CountsMatchingIntegers()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().Where(entry => entry.Readings.Count(value => value > 1) == 2).ToQueryString();
        Assert.Contains("\"App\".\"EF_JSON_TOKEN\"", sql);
        Assert.Contains(" > 1", sql);
        Assert.Contains("COUNT(*)", sql);
    }

    /// <summary>Flattening must retain repeated values and correlate each reading to its own row.</summary>
    [Fact]
    public void FlattensFilteredArray()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().SelectMany(entry => entry.Readings.Where(value => value > 0),
            (entry, value) => new { entry.Id, Value = value }).ToQueryString();
        Assert.DoesNotContain("APPLY", sql);
        Assert.Contains("INNER JOIN", sql);
        Assert.Contains("'#'", sql);
        Assert.Contains(" > 0", sql);
    }

    /// <summary>JSON decoding prevents commas and brackets inside strings from changing element boundaries.</summary>
    [Fact]
    public void ReadsAnExactStringIndex()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().Where(entry => entry.Names[1] == "a,b]").ToQueryString();
        Assert.Contains("\"Names\", '/1'", sql);
        Assert.Contains("'a,b]'", sql);
        Assert.DoesNotContain("INSTR(", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>UTC JSON values use an ISO separator and a timezone marker absent from OpenEdge TIMESTAMP.</summary>
    [Fact]
    public void ReadsAnExactDateTimeIndex()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().Where(entry => entry.Times[1] == new DateTime(2020, 1, 10, 12, 30, 0, DateTimeKind.Utc))
            .ToQueryString();
        Assert.Contains("\"Times\", '/1'", sql);
        Assert.Contains("'T'", sql);
        Assert.Contains("'Z'", sql);
        Assert.Contains(" AS timestamp)", sql, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A JSON null element belongs to the collection only at an existing array position.</summary>
    [Fact]
    public void SearchesForNullElements()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().Where(entry => entry.Names.Contains(null)).ToQueryString();
        Assert.Contains("'#'", sql);
        Assert.Contains("IS NULL", sql);
        Assert.Contains("EF_JSON_TOKEN", sql);
    }

    /// <summary>Both filtered and unfiltered membership keep correlated values out of the SQL projection.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TestsMembershipInsideTheSubquery(bool filtered)
    {
        using ArrayContext context = CreateContext();
        IQueryable<Entry> entries = context.Set<Entry>();
        string sql = filtered
            ? entries.Where(entry => entry.Readings.Where(value => value > 1).Contains(11)).ToQueryString()
            : entries.Where(entry => entry.Names.Contains("10")).ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.DoesNotContain(" IN (", sql);
        Assert.Contains(filtered ? " = 11" : " = '10'", sql);
        if (filtered)
        {
            Assert.Contains(" > 1", sql);
        }
    }

    /// <summary>Counting a filtered page must preserve both the predicate and the requested window.</summary>
    [Fact]
    public void CountsTheFilteredPage()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>()
            .Where(entry => entry.Readings.Where(value => value > 1).Skip(1).Take(2).Count() == 1)
            .ToQueryString();

        Assert.Contains("COUNT(*)", sql);
        Assert.Contains(" > 1", sql);
        Assert.Contains("LEAST(", sql);
        Assert.Contains("GREATEST(", sql);
        Assert.DoesNotContain("OFFSET", sql);
        Assert.DoesNotContain("FETCH FIRST", sql);
    }

    /// <summary>Consecutive ordinal ranges can be sliced directly in the join predicate.</summary>
    [Fact]
    public void ProjectsAnArrayPageInOriginalOrder()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().OrderBy(entry => entry.Id)
            .Select(entry => entry.Optional.Skip(2).Take(3).ToList()).ToQueryString();

        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("\"_ord\" >= 2", sql);
        Assert.Contains(" < 3", sql);
        Assert.DoesNotContain("APPLY", sql);
        Assert.DoesNotContain("OFFSET", sql);
        Assert.DoesNotContain("FETCH FIRST", sql);
    }

    /// <summary>An empty projection must leave its owner intact and produce no child identifiers.</summary>
    [Fact]
    public void ProjectsAnEmptyArrayAlongsideNullElements()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().OrderBy(entry => entry.Id).Select(entry => new
        {
            Empty = entry.Optional.Where(value => false).ToList(),
            Nulls = entry.Optional.Where(value => value == null).ToList()
        }).ToQueryString();

        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains(" IS NULL", sql);
        Assert.Contains(" IS NOT NULL", sql);
        Assert.DoesNotContain(" ON 0 = 1", sql);
        Assert.Contains("CAST(NULL", sql);
        Assert.DoesNotContain("CAST(NULL", sql[sql.LastIndexOf("ORDER BY", StringComparison.Ordinal)..]);
        Assert.DoesNotContain("APPLY", sql);
    }

    /// <summary>A unique position must not make duplicate values distinct in the projected collection.</summary>
    [Fact]
    public void ProjectsTheFirstPositionOfEachDistinctValue()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().OrderBy(entry => entry.Id)
            .Select(entry => entry.Readings.Distinct().ToList()).ToQueryString();

        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("LOCATE(", sql);
        Assert.Contains("INSTR(", sql);
        Assert.Contains("'-0', '0'", sql);
        Assert.DoesNotContain("SELECT DISTINCT", sql);
        Assert.DoesNotContain("APPLY", sql);
    }

    /// <summary>Null is a value for Distinct and contributes at most one to the count.</summary>
    [Fact]
    public void CountsDistinctNullableValues()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().Where(entry => entry.Optional.Distinct().Count() == 3).ToQueryString();

        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("LOCATE(", sql);
        Assert.Contains("INSTR(", sql);
        Assert.DoesNotContain("SELECT DISTINCT", sql);
    }

    /// <summary>Filtering can change the first occurrence of a token and requires ordinary SQL DISTINCT.</summary>
    [Fact]
    public void AvoidsFirstOccurrenceWhenPredicatesPrecedeDistinct()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>()
            .Where(entry => entry.Readings.Where(value => value > 3).Distinct().Count() == 2).ToQueryString();

        Assert.Contains("SELECT DISTINCT", sql);
        Assert.DoesNotContain("LOCATE(", sql);
    }

    /// <summary>EF limits nested Single queries to one row and supplies the default for an absent element.</summary>
    [Fact]
    public void UsesTheFirstTokenWhenEfLimitsTheResultToOne()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().Where(entry => entry.Readings.SingleOrDefault() == 1).ToQueryString();

        Assert.Contains("\"Readings\", '/0'", sql);
        Assert.Contains("COALESCE(", sql);
        Assert.DoesNotContain("SYSCALCTABLE", sql);
    }

    /// <summary>Filtering can move the requested element away from its original ordinal.</summary>
    [Fact]
    public void FindsAnElementByItsFilteredPosition()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>()
            .Where(entry => entry.Readings.Where(number => number > 1).ElementAt(0) == 11).ToQueryString();

        Assert.Contains("SELECT \"v\".\"_ord\"", sql);
        Assert.Contains(" > 1", sql);
        Assert.Contains("ORDER BY", sql);
        Assert.Contains("EF_JSON_TOKEN", sql);
    }

    /// <summary>A value ordering must select the position of the requested value.</summary>
    [Fact]
    public void FindsAnElementByItsOrderedPosition()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>()
            .Where(entry => entry.Readings.OrderByDescending(number => number).ElementAt(0) == 111).ToQueryString();

        Assert.Contains("SELECT \"v\".\"_ord\"", sql);
        Assert.Contains(" DESC", sql);
        Assert.Contains("EF_JSON_TOKEN", sql);
    }

    /// <summary>Sorting nullable values can move the first element away from ordinal zero.</summary>
    [Fact]
    public void RanksNullableIntegersBeforeSkipping()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().OrderBy(entry => entry.Id)
            .Select(entry => entry.Optional.OrderBy(number => number).Skip(1).ToList()).ToQueryString();

        Assert.Contains("LEFT JOIN", sql);
        Assert.Contains("'@A/'", sql);
        Assert.Contains(" > 1", sql);
        Assert.Contains(" IS NULL THEN 0", sql);
        Assert.Contains("ORDER BY", sql);
        Assert.DoesNotContain("APPLY", sql);
        Assert.DoesNotContain("OFFSET", sql);
        Assert.Equal(1, sql.Split("1000 * d.n").Length - 1);
    }

    /// <summary>The predicate selects the values that take part in the ranking.</summary>
    [Fact]
    public void RanksFilteredIntegersInDescendingOrder()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().OrderBy(entry => entry.Id)
            .Select(entry => entry.Readings.Where(number => number > 3)
                .OrderByDescending(number => number).Skip(2).Take(4).ToList()).ToQueryString();

        Assert.Contains("'@D:GT:3/'", sql);
        Assert.Contains(" > 2", sql);
        Assert.Contains(" <= 6", sql);
        Assert.Contains(" DESC", sql);
        Assert.DoesNotContain("APPLY", sql);
        Assert.Equal(1, sql.Split("1000 * d.n").Length - 1);
    }

    /// <summary>Without a sort a filter still changes the position of subsequent items.</summary>
    [Fact]
    public void PagesMatchingElementsInOriginalOrder()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().OrderBy(entry => entry.Id)
            .Select(entry => entry.Readings.Where(number => number < -1).Take(2).ToList()).ToQueryString();

        Assert.Contains("'@N:LT:-1/'", sql);
        Assert.Contains(" <= 2", sql);
        Assert.DoesNotContain("APPLY", sql);
        Assert.DoesNotContain("FETCH FIRST", sql);
    }

    /// <summary>An arbitrary sort key must not be replaced with the unmodified integer value.</summary>
    [Fact]
    public void DoesNotRankByTheWrongSortExpression()
    {
        using ArrayContext context = CreateContext();
        string sql = context.Set<Entry>().OrderBy(entry => entry.Id)
            .Select(entry => entry.Readings.OrderBy(number => number % 3).Skip(1).ToList()).ToQueryString();

        Assert.DoesNotContain("'@A/", sql);
        Assert.Contains("MOD(", sql);
    }

    private static ArrayContext CreateContext()
    {
        DbContextOptions<ArrayContext> options = new DbContextOptionsBuilder<ArrayContext>().UseOpenEdge("DSN=Offline").Options;
        return new ArrayContext(options);
    }

    private sealed class ArrayContext(DbContextOptions<ArrayContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Entry>(entity =>
            {
                entity.ToTable("Entries", "App");
                entity.PrimitiveCollection(entry => entry.Readings).HasMaxLength(4096);
                entity.PrimitiveCollection(entry => entry.Optional).HasMaxLength(4096);
                entity.PrimitiveCollection(entry => entry.Names).HasMaxLength(4096);
                entity.PrimitiveCollection(entry => entry.Times).HasMaxLength(4096);
            });
        }
    }

    private sealed class Entry
    {
        public int Id { get; set; }
        public int[] Readings { get; set; } = [];
        public int?[] Optional { get; set; } = [];
        public string?[] Names { get; set; } = [];
        public DateTime[] Times { get; set; } = [];
    }
}
