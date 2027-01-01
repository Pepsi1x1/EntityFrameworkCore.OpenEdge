#nullable enable

using System;
using System.Data.Common;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks typed comparisons against the elements of bounded JSON arrays.</summary>
public sealed class OpenEdgeTypedPrimitiveCollectionTests
{
    /// <summary>Object.Equals in a generic predicate compares values in their mapped SQL type.</summary>
    [Fact]
    public void ComparesEachStandardElementType()
    {
        using ArrayContext context = new ArrayContext();
        Assert.Contains(" AS smallint) = -214", CountQuery(context, (short)-214), StringComparison.OrdinalIgnoreCase);
        Assert.Contains(" AS integer) = 42", CountQuery(context, 42), StringComparison.OrdinalIgnoreCase);
        Assert.Contains(" AS bigint) = 372036854775808", CountQuery(context, 372036854775808L), StringComparison.OrdinalIgnoreCase);
        Assert.Contains(" AS decimal(18,2)) = 456.75", CountQuery(context, 456.75m), StringComparison.OrdinalIgnoreCase);
        Guid id = new Guid("1c043869-c099-4bb6-8021-0673250751ed");
        Assert.Contains($", 2) = '{id}'", CountQuery(context, id));
        Assert.Contains(", 2) = 'a,b'", CountQuery(context, "a,b"));
        Assert.Contains(" AS bit) = 0", CountQuery(context, false), StringComparison.OrdinalIgnoreCase);
        Assert.Contains(" AS bit) = 1", CountQuery(context, true), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The element precision and scale must survive the comparison.</summary>
    [Fact]
    public void PreservesTheConfiguredDecimalScale()
    {
        using ArrayContext context = new ArrayContext();
        decimal expected = 456.750001m;
        string sql = context.Set<Other>().Where(row => row.Amounts.Count(amount => amount == expected) == 2)
            .ToQueryString();

        Assert.Contains(" AS decimal(24,6))", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(" = 456.750001", sql);
        Assert.DoesNotContain("LOCATE(", sql);
    }

    /// <summary>Only the correlated comparison uses a fresh escaped literal for each execution.</summary>
    [Fact]
    public void RebindsOnlyTheCorrelatedComparison()
    {
        using ArrayContext context = new ArrayContext();
        int key = 17;
        string expected = "O'Brien";
        IQueryable<Row<string>> query = context.Set<Row<string>>()
            .Where(row => row.Id == key && row.Values.Count(value => value == expected) == 2);

        using DbCommand first = query.CreateDbCommand();
        Assert.Single(first.Parameters);
        Assert.Equal(key, first.Parameters[0].Value);
        Assert.Contains(" = 'O''Brien'", first.CommandText);

        expected = "x,y'z";
        using DbCommand second = query.CreateDbCommand();
        Assert.Single(second.Parameters);
        Assert.Equal(key, second.Parameters[0].Value);
        Assert.Contains(" = 'x,y''z'", second.CommandText);
        Assert.DoesNotContain("O''Brien", second.CommandText);
    }

    /// <summary>Correlated lookups must stay out of OpenEdge IN projections.</summary>
    [Fact]
    public void ComparesGuidsInsideExists()
    {
        using ArrayContext context = new ArrayContext();
        Guid id = Guid.NewGuid();
        string sql = context.Set<Row<Guid>>().Where(row => row.Values.Contains(id)).ToQueryString();

        Assert.Contains("EXISTS", sql);
        Assert.Contains("EF_JSON_TOKEN", sql);
        Assert.DoesNotContain(" IN (", sql);
    }

    /// <summary>Unbounded arrays and nonstandard conversions do not opt in to the parser.</summary>
    [Fact]
    public void DeclinesUnboundedOrConvertedArrays()
    {
        using ArrayContext context = new ArrayContext();
        IQueryable<Other> rows = context.Set<Other>();
        Assert.Throws<InvalidOperationException>(() =>
            rows.Where(row => row.Unbounded.Count(number => number == 12) == 2).ToQueryString());
        Assert.Throws<InvalidOperationException>(() =>
            rows.Where(row => row.Converted.Count(number => number == 12) == 2).ToQueryString());
    }

    private static string CountQuery<T>(ArrayContext context, T value) where T : notnull
    {
        string sql = context.Set<Row<T>>().Where(row =>
            EF.Property<T[]>(row, nameof(row.Values)).AsQueryable()
                .Count(item => item.Equals((object)value)) == 2).ToQueryString();

        Assert.Contains("\"App\".\"EF_JSON_TOKEN\"", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("SUBSTRING(", sql);
        Assert.DoesNotContain("LOCATE(", sql);
        return sql;
    }

    private sealed class ArrayContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
            optionsBuilder.UseOpenEdge("DSN=Offline");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            Configure<short>(modelBuilder);
            Configure<int>(modelBuilder);
            Configure<long>(modelBuilder);
            Configure<decimal>(modelBuilder);
            Configure<Guid>(modelBuilder);
            Configure<string>(modelBuilder);
            Configure<bool>(modelBuilder);
            modelBuilder.Entity<Other>(entity =>
            {
                entity.ToTable("Other", "App");
                entity.PrimitiveCollection(row => row.Unbounded);
                entity.PrimitiveCollection(row => row.Amounts).HasMaxLength(4096)
                    .ElementType(element => element.HasPrecision(24, 6));
                ValueConverter<short, int> converter = new ValueConverter<short, int>(number => number + 1,
                    number => checked((short)(number - 1)));
                entity.PrimitiveCollection(row => row.Converted).HasMaxLength(4096)
                    .ElementType(element => element.HasConversion(converter));
            });
        }

        private static void Configure<T>(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Row<T>>(entity =>
            {
                entity.ToTable(typeof(T).Name + "Rows", "App");
                entity.PrimitiveCollection(row => row.Values).HasMaxLength(4096);
            });
        }
    }

    private sealed class Row<T>
    {
        public int Id { get; set; }
        public T[] Values { get; set; } = [];
    }

    private sealed class Other
    {
        public int Id { get; set; }
        public decimal[] Amounts { get; set; } = [];
        public long[] Unbounded { get; set; } = [];
        public short[] Converted { get; set; } = [];
    }
}
