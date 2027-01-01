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
    /// <summary>The SQL function must never be used on a column that has only a length configured.</summary>
    [Fact]
    public void DoesNotAssumeTheFunctionIsInstalledForAllBinaryColumns()
    {
        DbContextOptions<FileContext> options = new DbContextOptionsBuilder<FileContext>().UseOpenEdge("DSN=Offline").Options;
        using FileContext context = new FileContext(options);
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
    }

    private sealed class FileContext(DbContextOptions<FileContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Document>().Property(document => document.Body).HasMaxLength(100);
        }
    }

    private sealed class Document
    {
        public int Id { get; set; }

        public byte[] Body { get; set; } = [];
    }
}
