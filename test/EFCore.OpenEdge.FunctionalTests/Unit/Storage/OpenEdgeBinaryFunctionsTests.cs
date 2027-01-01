using System;
using System.Linq;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Checks byte access opt-in and installation without connecting to a database.</summary>
public sealed class OpenEdgeBinaryFunctionsTests
{
    /// <summary>Length checks must prevent the database evaluating a potentially invalid read eagerly.</summary>
    [Fact]
    public void PreservesLengthGuardOnTheSameArrayOnly()
    {
        using FileContext context = CreateContext();
        IQueryable<Document> files = context.Set<Document>();
        string first = files.Where(row => row.IndexOnly.Length >= 1 && row.IndexOnly.First() == 222).ToQueryString();
        string indexed = files.Where(row => row.IndexOnly.Length >= 3 && row.IndexOnly[2] == 190).ToQueryString();
        string alternative = files.Where(row => row.IndexOnly.Length == 0 || row.IndexOnly.First() == 222).ToQueryString();
        string unrelated = files.Where(row => row.Body.Length >= 1 && row.IndexOnly.First() == 222).ToQueryString();
        string unguarded = files.Where(row => row.IndexOnly[2] == 190).ToQueryString();
        Assert.Contains("CASE", first);
        Assert.Contains("CASE", indexed);
        Assert.Contains("CASE", alternative);
        Assert.DoesNotContain("CASE", unrelated);
        Assert.DoesNotContain("CASE", unguarded);
    }

    /// <summary>A search requires explicit opt-in even when indexed reads are available.</summary>
    [Fact]
    public void RetainsReadOnlyInstallations()
    {
        using FileContext context = CreateContext();
        string read = context.Set<Document>().Where(row => row.IndexOnly.First() == 255).ToQueryString();
        string search = context.Set<Document>().Select(row => row.IndexOnly.Contains((byte)255)).ToQueryString();
        Assert.Contains(OpenEdgeBinaryFunctions.FUNCTION_NAME, read);
        Assert.DoesNotContain(OpenEdgeBinaryFunctions.CONTAINS_FUNCTION_NAME, search);
    }

    /// <summary>Searches translate all three argument sources as unsigned bytes under the mapped owner.</summary>
    [Fact]
    public void TranslatesByteMembershipWithConstantsParametersAndColumns()
    {
        using FileContext context = CreateContext();
        byte value = 222;
        IQueryable<Document> files = context.Set<Document>();
        string constant = files.Where(row => row.Searchable.Contains((byte)255)).ToQueryString();
        string parameter = files.Where(row => row.Searchable.Contains(value)).ToQueryString();
        string column = files.Where(row => row.Searchable.Contains(row.Pattern)).ToQueryString();
        const string function = "\"Files\".\"EF_BYTE_CONTAINS\"(";
        Assert.Contains(function, constant);
        Assert.Contains("255", constant);
        Assert.Contains(function, parameter);
        Assert.Contains("?", parameter);
        Assert.Contains(function, column);
        Assert.Contains(".\"Pattern\"", column);
    }

    /// <summary>The SQL function must never be used on a column that has only a length configured.</summary>
    [Fact]
    public void DoesNotAssumeTheFunctionIsInstalledForAllBinaryColumns()
    {
        using FileContext context = CreateContext();
        string sql = context.Set<Document>().Select(document => document.Body.First()).ToQueryString();

        Assert.DoesNotContain(OpenEdgeBinaryFunctions.FUNCTION_NAME, sql);
        Assert.Contains("\"Body\"", sql);
    }

    /// <summary>Out-of-range capacities fail before the model selects a BLOB mapping.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(31996)]
    public void RequiresABoundedColumn(int length)
    {
        ModelBuilder builder = new ModelBuilder();
        PropertyBuilder<byte[]> property = builder.Entity<Document>().Property(document => document.Body);
        Assert.Throws<ArgumentOutOfRangeException>(() => property.UseOpenEdgeByteAccess(length));
    }

    /// <summary>Creation and removal must refer to the same quoted owner.</summary>
    [Fact]
    public void EscapesTheOwnerAndBindsNoOdbcParameters()
    {
        string create = OpenEdgeBinaryFunctions.CreateSql("branch\"east");
        Assert.StartsWith("CREATE FUNCTION \"branch\"\"east\".\"EF_BYTE_AT\"", create);
        Assert.DoesNotContain("?", create);
        Assert.Equal("DROP FUNCTION \"branch\"\"east\".\"EF_BYTE_AT\"", OpenEdgeBinaryFunctions.DropSql("branch\"east"));
        string search = OpenEdgeBinaryFunctions.CreateContainsSql("branch\"east");
        Assert.StartsWith("CREATE FUNCTION \"branch\"\"east\".\"EF_BYTE_CONTAINS\"", search);
        Assert.Contains("Byte.toUnsignedInt", search);
        Assert.DoesNotContain("?", search);
        Assert.Equal("DROP FUNCTION \"branch\"\"east\".\"EF_BYTE_CONTAINS\"", OpenEdgeBinaryFunctions.DropContainsSql("branch\"east"));
    }

    private static FileContext CreateContext()
        => new FileContext(new DbContextOptionsBuilder<FileContext>().UseOpenEdge("DSN=Offline", "Files").Options);

    private sealed class FileContext(DbContextOptions<FileContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Document>().Property(document => document.Body).HasMaxLength(100);
            modelBuilder.Entity<Document>().Property(document => document.IndexOnly).UseOpenEdgeByteAccess(100);
            modelBuilder.Entity<Document>().Property(document => document.Searchable).UseOpenEdgeByteAccess(100, enableContains: true);
        }
    }

    private sealed class Document
    {
        public int Id { get; set; }

        public byte[] Body { get; set; } = [];
        public byte[] IndexOnly { get; set; } = [];
        public byte[] Searchable { get; set; } = [];
        public byte Pattern { get; set; }
    }
}
