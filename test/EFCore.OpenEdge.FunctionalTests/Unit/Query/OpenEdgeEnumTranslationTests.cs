using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies that enum string conversion uses the model's store representation.</summary>
public sealed class OpenEdgeEnumTranslationTests
{
    /// <summary>Known enum values use their names and unknown values retain the numeric fallback.</summary>
    [Fact]
    public void NumericEnumProjectsNamesForDeclaredValues()
    {
        using AccessContext context = CreateContext();
        string sql = context.Set<Entry>().Select(entry => entry.Rights.ToString()).ToQueryString();

        Assert.Contains("CASE", sql);
        Assert.Contains("'Read'", sql);
        Assert.Contains("'Write'", sql);
        Assert.Contains("'ReadWrite'", sql);
        Assert.Contains("CAST(", sql);
    }

    /// <summary>Nullable enum projections preserve Nullable.ToString's empty result for null.</summary>
    [Fact]
    public void NullableEnumProjectsNamesOrEmptyString()
    {
        using AccessContext context = CreateContext();
        string sql = context.Set<Entry>().Select(entry => entry.State.ToString()).ToQueryString();

        Assert.Contains("CASE", sql);
        Assert.Contains("'Pending'", sql);
        Assert.Contains("'Completed'", sql);
        Assert.Contains("''", sql);
    }

    /// <summary>String predicates can search the names of numerically stored enum values on the server.</summary>
    [Fact]
    public void NullableEnumSupportsSearchingByName()
    {
        using AccessContext context = CreateContext();
        string sql = context.Set<Entry>().Where(entry => entry.State.ToString()!.Contains("Pend"))
            .Select(entry => entry.Id).ToQueryString();

        Assert.Contains("CASE", sql);
        Assert.Contains("'Pending'", sql);
        Assert.Contains("LIKE '%Pend%'", sql);
    }

    /// <summary>A configured string conversion already stores the enum name.</summary>
    [Fact]
    public void StringConvertedEnumUsesStoredName()
    {
        using AccessContext context = CreateContext();
        string sql = context.Set<Entry>().Where(entry => entry.StoredName.ToString().Contains("Pend"))
            .Select(entry => entry.Id).ToQueryString();

        Assert.Contains("\"StoredName\"", sql);
        Assert.Contains("LIKE '%Pend%'", sql);
        Assert.DoesNotContain("CASE", sql);
    }

    /// <summary>Ordinary numbers still convert through a direct SQL cast.</summary>
    [Fact]
    public void IntegerToStringStillUsesCast()
    {
        using AccessContext context = CreateContext();
        string sql = context.Set<Entry>().Select(entry => entry.Id.ToString()).ToQueryString();

        Assert.Contains("CAST(", sql);
        Assert.DoesNotContain("CASE", sql);
    }

    private static AccessContext CreateContext()
    {
        DbContextOptions<AccessContext> options = new DbContextOptionsBuilder<AccessContext>()
            .UseOpenEdge("DSN=Offline").Options;
        return new AccessContext(options);
    }

    private sealed class AccessContext(DbContextOptions<AccessContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Entry>().Property(entry => entry.StoredName).HasConversion<string>();
        }
    }

    private sealed class Entry
    {
        public int Id { get; set; }
        public Permissions Rights { get; set; }
        public WorkflowState? State { get; set; }
        public WorkflowState StoredName { get; set; }
    }

    [Flags]
    private enum Permissions
    {
        None = 0,
        Read = 1,
        Write = 2,
        ReadWrite = Read | Write
    }

    private enum WorkflowState
    {
        Pending,
        Completed
    }
}
