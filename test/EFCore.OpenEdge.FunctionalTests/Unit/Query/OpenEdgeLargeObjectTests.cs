#nullable enable

using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Protects OpenEdge from unsupported parameter comparisons against large objects.</summary>
    public sealed class OpenEdgeLargeObjectTests
    {
        /// <summary>Only unbounded binary tokens need the default comparable width.</summary>
        [Fact]
        public void ConcurrencyUsesComparableStorageAndRespectsConfiguredWidths()
        {
            using DocumentContext context = new DocumentContext();
            IEntityType type = context.Model.FindEntityType(typeof(Document))!;
            Assert.Equal("varbinary(31995)", type.FindProperty(nameof(Document.Version))!.GetColumnType());
            Assert.Null(type.FindProperty(nameof(Document.Version))!.GetMaxLength());
            Assert.Equal("varbinary(12)", type.FindProperty(nameof(Document.Stamp))!.GetColumnType());
            Assert.Equal(12, type.FindProperty(nameof(Document.Stamp))!.GetMaxLength());
            IProperty timestamp = type.FindProperty(nameof(Document.Timestamp))!;
            Assert.True(timestamp.IsConcurrencyToken);
            Assert.Null(timestamp.GetMaxLength());
            Assert.Equal("varbinary(31995)", timestamp.GetColumnType());
            Assert.Equal("blob(1073741823)", type.FindProperty(nameof(Document.Contents))!.GetColumnType());

            byte[] version = [1, 2];
            string sql = context.Set<Document>().Where(document => document.Version == version).ToQueryString();
            Assert.Contains("\"Version\" = ?", sql);
        }

        /// <summary>Reject BLOB and CLOB comparisons while allowing retrieval and null tests.</summary>
        [Fact]
        public void LargeObjectsSupportNullTestsButRejectValueComparisons()
        {
            using DocumentContext context = new DocumentContext();
            DbSet<Document> documents = context.Set<Document>();
            byte[] bytes = [3, 4];
            string text = "document";
            Assert.Throws<NotSupportedException>(() => documents.Where(document => document.Contents == bytes).ToQueryString());
            Assert.Throws<NotSupportedException>(() => documents.Where(document => document.Text != text).ToQueryString());

            string sql = documents.Where(document => document.Contents == null && document.Text != null).ToQueryString();
            Assert.Contains("\"Contents\" IS NULL", sql);
            Assert.Contains("\"Text\" IS NOT NULL", sql);
        }

        private sealed class DocumentContext : DbContext
        {
            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
                => optionsBuilder.UseOpenEdge("DSN=Offline");

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Document>().Property(document => document.Version).IsConcurrencyToken();
                modelBuilder.Entity<Document>().Property(document => document.Stamp).HasMaxLength(12).IsConcurrencyToken();
                modelBuilder.Entity<Document>().Property(document => document.Text).HasColumnType("clob");
            }
        }

        private sealed class Document
        {
            public int Id { get; set; }
            public byte[] Version { get; set; } = [];
            public byte[] Stamp { get; set; } = [];
            [MaxLength]
            [Timestamp]
            public byte[] Timestamp { get; set; } = [];

            public byte[]? Contents { get; set; }
            public string? Text { get; set; }
        }
    }
}
