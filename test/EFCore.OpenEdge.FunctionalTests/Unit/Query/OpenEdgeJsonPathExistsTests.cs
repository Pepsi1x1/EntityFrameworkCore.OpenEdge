#nullable enable

using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies that JSON path existence checks use bounded documents and typed path segments.</summary>
public sealed class OpenEdgeJsonPathExistsTests
{
    /// <summary>All three document mappings must distinguish a missing path from JSON null.</summary>
    [Fact]
    public void ReadsBoundedDocumentTypes()
    {
        using DocumentContext context = new DocumentContext();
        IQueryable<Item> items = context.Set<Item>();
        string raw = items.Where(value => EF.Functions.JsonPathExists(value.Raw, "$.OptionalInt")).ToQueryString();
        string owned = items.Where(value => EF.Functions.JsonPathExists(value.Child, "$.OptionalInt")).ToQueryString();
        string complex = items.Where(value => EF.Functions.JsonPathExists(value.Detail, "$.OptionalInt")).ToQueryString();

        Assert.Contains("\"EF_JSON_TOKEN\"(\"i\".\"Raw\", '+/POptionalInt')", raw);
        Assert.Contains("\"EF_JSON_TOKEN\"(\"i\".\"Child\", '+/POptionalInt')", owned);
        Assert.Contains("\"EF_JSON_TOKEN\"(\"i\".\"Detail\", '+/POptionalInt')", complex);
        Assert.Contains(" = '11'", complex);
    }

    /// <summary>SQL NULL has no root path. The JSON literal null does have one.</summary>
    [Fact]
    public void GuardsNullableDocumentsBeforeCallingJava()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Item>().Where(value =>
            EF.Functions.JsonPathExists(value.Doc!, "$")).ToQueryString();

        Assert.Contains("WHEN \"i\".\"Doc\" IS NULL THEN '0'", sql);
        Assert.Contains("\"Support\".\"EF_JSON_TOKEN\"(COALESCE(\"i\".\"Doc\", CAST('null' AS VARCHAR(1024))), '+')", sql);
        Assert.Contains(" = '11'", sql);
    }

    /// <summary>The raw lookup used by the integration test has two independently nullable inputs.</summary>
    [Fact]
    public void ProtectsBothArgumentsWithoutTruncatingEitherValue()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Item>().OrderBy(item => item.Id)
            .Select(item => DocumentContext.Lookup(item.Doc, item.Path)).ToQueryString();

        Assert.Contains("WHEN \"i\".\"Doc\" IS NULL OR \"i\".\"Path\" IS NULL THEN '0'", sql);
        Assert.Contains("\"Support\".\"EF_JSON_TOKEN\"(COALESCE(\"i\".\"Doc\", CAST('null' AS VARCHAR(1024))), "
            + "COALESCE(\"i\".\"Path\", CAST('' AS VARCHAR(1024))))", sql);
    }

    /// <summary>Escaped names retain their token type even when they resemble an array index.</summary>
    [Fact]
    public void EncodesQuotedKeysAndPositions()
    {
        using DocumentContext context = new DocumentContext();
        string sql = context.Set<Item>().Where(value =>
            !EF.Functions.JsonPathExists(value.Raw, "$.\"a/~b\"[12].\"0\"")).ToQueryString();

        Assert.Contains("'+/Pa~1~0b/I12/P0'", sql);
        Assert.Contains("COALESCE(", sql);
    }

    /// <summary>A wildcard or an unbounded document cannot use a single bounded pointer.</summary>
    [Fact]
    public void RejectsUnsupportedPathsAndClobs()
    {
        using DocumentContext context = new DocumentContext();
        IQueryable<Item> items = context.Set<Item>();
        Assert.Throws<InvalidOperationException>(() => items.Where(value =>
            EF.Functions.JsonPathExists(value.Raw, "$.list[*]")).ToQueryString());
        Assert.Throws<InvalidOperationException>(() => items.Where(value =>
            EF.Functions.JsonPathExists(value.Unbounded, "$.id")).ToQueryString());
        Assert.Throws<InvalidOperationException>(() => items.Where(value =>
            EF.Functions.JsonPathExists(value.Raw, "$.\"id\\u0000suffix\"")).ToQueryString());
    }

    private sealed class DocumentContext : DbContext
    {
        [DbFunction("EF_JSON_TOKEN", "Support")]
        public static string Lookup(string? doc, string? path) => throw new NotSupportedException();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
            optionsBuilder.UseOpenEdge("DSN=Offline");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Item>(entity =>
            {
                entity.ToTable("Items", "Support");
                entity.Property(value => value.Raw).HasMaxLength(4096);
                entity.Property(value => value.Doc).HasMaxLength(1024);
                entity.Property(value => value.Path).HasMaxLength(1024);
                entity.Property(value => value.Unbounded).HasColumnType("clob");
                entity.OwnsOne(value => value.Child, child =>
                {
                    child.ToJson();
                    child.OwnedEntityType.SetContainerColumnType("varchar(4096)");
                });
                entity.ComplexProperty(value => value.Detail, details =>
                {
                    details.ToJson();
                    details.Metadata.ComplexType.SetContainerColumnType("varchar(4096)");
                });
            });
        }
    }

    private sealed class Item
    {
        public int Id { get; set; }
        public required string Raw { get; set; }
        public string? Doc { get; set; }
        public string? Path { get; set; }
        public required string Unbounded { get; set; }
        public required Child Child { get; set; }
        public required Detail Detail { get; set; }
    }

    private sealed class Child
    {
        public int? OptionalInt { get; set; }
    }

    private sealed class Detail
    {
        public int? OptionalInt { get; set; }
    }
}
