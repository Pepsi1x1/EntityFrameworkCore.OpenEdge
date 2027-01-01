using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks integral operators against the signed SQL types used for unsigned CLR values.</summary>
public sealed class OpenEdgeIntegralOperatorTests
{
    /// <summary>The remainder is computed outside the page and retains the full UInt32 range.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FiltersAnUnsignedPageByRemainder(bool skip)
    {
        using ArithmeticContext context = CreateContext();
        IOrderedQueryable<Number> ordered = context.Set<Number>().OrderBy(row => row.Id);
        string sql = (skip ? ordered.Skip(3) : ordered.Take(3)).Where(row => row.Id % 2U == 0U).ToQueryString();

        Assert.DoesNotContain("%", sql);
        Assert.Contains(skip ? "\"oe_position\" > 3" : "\"oe_position\" <= 3", sql);
        Assert.Matches("WHERE \\(CAST\\(MOD\\(\"\\w+\"[.]\"Id\", 2\\) AS BIGINT\\)\\) = 0", sql);
    }

    /// <summary>Nullable operands and promoted small integers keep their result storage type.</summary>
    [Fact]
    public void UsesTheMappedRemainderWidth()
    {
        using ArithmeticContext context = CreateContext();
        string sql = context.Set<Number>().Select(row => new
        {
            Promoted = row.Small % 5,
            Unsigned = row.Optional % 7U,
            Signed = row.Large % 11L
        }).ToQueryString();

        Assert.DoesNotContain("%", sql);
        Assert.Matches("MOD\\(\"\\w+\"[.]\"Small\", 5\\) AS INTEGER\\)", sql);
        Assert.Matches("MOD\\(.*\"Optional\", 7\\) AS BIGINT\\)", sql);
        Assert.Matches("MOD\\(.*\"Large\", 11\\) AS BIGINT\\)", sql);
    }

    /// <summary>Integer division truncates, while decimal division keeps its fractional result.</summary>
    [Fact]
    public void LeavesFractionalDivisionAlone()
    {
        using ArithmeticContext context = CreateContext();
        string sql = context.Set<Number>().Select(row => new
        {
            Integer = row.Optional / 3U,
            Fraction = row.Price / 3M
        }).ToQueryString();

        Assert.Matches("CAST\\(\"\\w+\"[.]\"Optional\" / 3 AS BIGINT\\)", sql);
        Assert.Matches("\"Price\" / 3", sql);
        Assert.DoesNotMatch("CAST\\(\"\\w+\"[.]\"Price\" /", sql);
    }

    private static ArithmeticContext CreateContext()
    {
        DbContextOptions<ArithmeticContext> options = new DbContextOptionsBuilder<ArithmeticContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new ArithmeticContext(options);
    }

    private sealed class ArithmeticContext(DbContextOptions<ArithmeticContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Number>();
    }

    private sealed class Number
    {
        public uint Id { get; set; }
        public uint? Optional { get; set; }
        public ushort Small { get; set; }
        public long Large { get; set; }
        public decimal Price { get; set; }
    }
}
