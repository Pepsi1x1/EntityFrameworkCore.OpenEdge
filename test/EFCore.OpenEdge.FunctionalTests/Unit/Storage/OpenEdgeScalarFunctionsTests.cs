using System;
using System.Linq;
using System.Text.RegularExpressions;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Checks bounded joins and the SQL surface of the optional scalar functions.</summary>
public sealed class OpenEdgeScalarFunctionsTests
{
    /// <summary>Declared maximum widths can sum beyond the text limit even for a short result.</summary>
    [Fact]
    public void JoinsBoundedStringsWithoutTruncatingOperands()
    {
        using TextContext context = new TextContext();
        string suffix = "suffix";
        string text = context.Set<Row>().Where(row =>
            string.Join("|", new[] { row.Name, suffix, null, "end" }) == "Seattle|suffix||end").ToQueryString();
        Assert.Contains(" || ", text);
        Assert.Contains("?", text);
        Assert.DoesNotContain("CAST(", text);
        Assert.DoesNotContain("CLOB", text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A genuine large object must still be rejected before the statement reaches OpenEdge.</summary>
    [Fact]
    public void DoesNotBypassLargeObjectComparisonChecks()
    {
        using TextContext context = new TextContext();
        IQueryable<Row> query = context.Set<Row>().Where(row => string.Join("|", new[] { row.Name, row.Body }) == "a|b");
        NotSupportedException error = Assert.Throws<NotSupportedException>(() => query.ToQueryString());
        Assert.Contains("clob", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The original model never calls functions unless the installation is configured.</summary>
    [Fact]
    public void OptionalFunctionsAreNotAssumed()
    {
        using TextContext context = new TextContext();
        IQueryable<Row> rows = context.Set<Row>();
        Assert.Throws<InvalidOperationException>(() => rows.Where(row => Guid.NewGuid() != Guid.Empty).ToQueryString());
        Assert.Throws<InvalidOperationException>(() => rows.Where(row => Regex.IsMatch("Seattle", row.Name)).ToQueryString());
    }

    /// <summary>Both calls use the installed owner, including in projected values.</summary>
    [Fact]
    public void UsesMappedFunctionsForPredicatesAndProjections()
    {
        using InstalledContext context = new InstalledContext();
        string text = context.Set<Row>()
            .Where(row => Regex.IsMatch("Seattle", row.Name))
            .Select(row => Guid.NewGuid()).ToQueryString();
        Assert.Contains("\"branch\"\"east\".\"EF_NEW_GUID\"()", text);
        Assert.Contains("\"branch\"\"east\".\"EF_REGEX_MATCH\"(", text);
        Assert.Contains(".\"Name\"", text);
    }

    /// <summary>DDL quotes the validated owner and sends a single statement without parameter markers.</summary>
    [Fact]
    public void GeneratesMatchingInstallAndRemovalCommands()
    {
        const string schema = "branch\"east";
        string guid = OpenEdgeScalarFunctions.CreateGuidSql(schema);
        string regex = OpenEdgeScalarFunctions.CreateRegexSql(schema);
        Assert.StartsWith("CREATE FUNCTION \"branch\"\"east\".\"EF_NEW_GUID\"", guid);
        Assert.StartsWith("CREATE FUNCTION \"branch\"\"east\".\"EF_REGEX_MATCH\"", regex);
        Assert.DoesNotContain("?", guid);
        Assert.DoesNotContain("?", regex);
        Assert.Equal("DROP FUNCTION \"branch\"\"east\".\"EF_NEW_GUID\"", OpenEdgeScalarFunctions.DropGuidSql(schema));
        Assert.Equal("DROP FUNCTION \"branch\"\"east\".\"EF_REGEX_MATCH\"", OpenEdgeScalarFunctions.DropRegexSql(schema));
        Assert.Throws<ArgumentException>(() => OpenEdgeScalarFunctions.CreateGuidSql(new string('a', 33)));
        Assert.Throws<ArgumentException>(() => OpenEdgeScalarFunctions.CreateRegexSql("invalid\0owner"));
    }

    private class TextContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseOpenEdge("DSN=Offline");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Row>().Property(row => row.Name).HasMaxLength(31995);
            modelBuilder.Entity<Row>().Property(row => row.Body).HasColumnType("clob");
        }
    }

    private sealed class InstalledContext : TextContext
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.UseOpenEdgeGuidGeneration("branch\"east").UseOpenEdgeTrustedJavaRegex("branch\"east");
        }
    }

    private sealed class Row
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Body { get; set; }
    }
}
