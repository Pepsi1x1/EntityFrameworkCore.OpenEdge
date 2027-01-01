#nullable enable

using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Checks whether an inline union can be reduced to one independent column projection.</summary>
public sealed class OpenEdgeInlineUnionTests
{
    /// <summary>The full table contains each owner's value and UNION eliminates duplicate rows.</summary>
    [Fact]
    public void UsesDistinctTableValues()
    {
        using UnionContext context = new UnionContext();
        IQueryable<Entry> entries = context.Set<Entry>();
        string sql = entries.Select(entry => new
        {
            entry.Id,
            Values = new[] { entry.Name }.Union(entries.OrderBy(other => other.Id).Select(other => other.Name)).ToList()
        }).OrderBy(row => row.Id).ToQueryString();

        Assert.Contains("CROSS JOIN", sql);
        Assert.Contains("SELECT DISTINCT", sql);
        Assert.Contains("\"Name\" AS \"Value\"", sql);
        Assert.DoesNotContain("UNION", sql);
        Assert.DoesNotContain("APPLY", sql);
    }

    /// <summary>A filtered arm need not include the owner, and another column need not contain the value.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PreservesAnAdditionalValue(bool filtered)
    {
        using UnionContext context = new UnionContext();
        IQueryable<Entry> entries = context.Set<Entry>();
        IQueryable<string> otherValues = filtered
            ? entries.Where(other => other.Id > 1).Select(other => other.Name)
            : entries.Select(other => other.Code);
        string sql = entries.Select(entry => new
        {
            entry.Id,
            Values = new[] { entry.Name }.Union(otherValues).ToList()
        }).OrderBy(row => row.Id).ToQueryString();

        Assert.Contains("UNION", sql);
        Assert.Contains("\"Name\"", sql);
        Assert.Contains(filtered ? "WHERE" : "\"Code\"", sql);
    }

    private sealed class UnionContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
            optionsBuilder.UseOpenEdge("DSN=Offline");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Entry>().ToTable("Entries", "App");
        }
    }

    private sealed class Entry
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }
}
