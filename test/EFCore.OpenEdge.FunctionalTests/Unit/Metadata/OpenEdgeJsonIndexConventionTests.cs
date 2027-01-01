using System;
using System.Collections.Generic;
using System.Data.Odbc;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Metadata;

/// <summary>Checks storage selection for whole-document JSON indexes.</summary>
public sealed class OpenEdgeJsonIndexConventionTests
{
    private const string MEMBER_INDEX = "IX_Records_Events_First_Detail_From_History";

    /// <summary>JSON path metadata retains its logical name while the generated column index fits OpenEdge.</summary>
    [Fact]
    public void MapsCollectionMembersToTheBoundedContainer()
    {
        using DocumentContext context = new DocumentContext();
        IEntityType entity = context.Model.FindEntityType(typeof(Record));
        IIndex index = entity.GetIndexes().Single(candidate => candidate.Name == MEMBER_INDEX);
        string name = index.GetDatabaseName();
        Assert.InRange(name.Length, 1, 32);
        ITable table = context.Model.GetRelationalModel().FindTable("Records", "PUB");
        Assert.Equal("varchar(255)", table.FindColumn("Events").StoreType);
        Assert.Contains($"CREATE INDEX \"{name}\" ON \"PUB\".\"Records\" (\"Events\")", context.Database.GenerateCreateScript());
    }

    /// <summary>Whole-document uniqueness cannot substitute for a unique JSON member.</summary>
    [Fact]
    public void RejectsUniqueMemberIndex()
    {
        using UniqueMemberContext context = new UniqueMemberContext();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => context.Model);
        Assert.Contains("unique index on a member", error.Message);
    }

    /// <summary>Only the indexed default storage changes. Explicit widths and ordinary documents are preserved.</summary>
    [Fact]
    public void UsesBoundedDefaultForIndexedDocuments()
    {
        using DocumentContext context = new DocumentContext();
        ITable table = context.Model.GetRelationalModel().FindTable("Records", "PUB");
        Assert.Equal("varchar(255)", table.FindColumn("Indexed").StoreType);
        Assert.Equal("varchar(512)", table.FindColumn("Configured").StoreType);
        Assert.Equal("clob", table.FindColumn("Unindexed").StoreType);
        string script = context.Database.GenerateCreateScript();
        Assert.Contains("CREATE INDEX \"IX_Records_Indexed\" ON \"PUB\".\"Records\" (\"Indexed\")", script);
    }

    /// <summary>Oversized payloads never reach the driver, whether bound as parameters or emitted as literals.</summary>
    [Fact]
    public void ValidatesSerializedLengthBeforeBinding()
    {
        using DocumentContext context = new DocumentContext();
        using OdbcCommand command = new OdbcCommand();
        ITable table = context.Model.GetRelationalModel().FindTable("Records", "PUB");
        RelationalTypeMapping mapping = table.FindColumn("Indexed").StoreTypeMapping;
        string full = "\"" + new string('x', 253) + "\"";
        string oversized = "\"" + new string('x', 254) + "\"";
        Assert.Equal(full, mapping.CreateParameter(command, "full", full).Value);
        Assert.Throws<InvalidOperationException>(() => mapping.CreateParameter(command, "tooLong", oversized));
        Assert.Throws<InvalidOperationException>(() => mapping.GenerateSqlLiteral(oversized));
        Assert.Equal(oversized, table.FindColumn("Configured").StoreTypeMapping.CreateParameter(command, "wide", oversized).Value);
        Assert.Equal(oversized, table.FindColumn("Unindexed").StoreTypeMapping.CreateParameter(command, "lob", oversized).Value);
    }

    private class DocumentContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseOpenEdge("DSN=ModelOnly", "PUB");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var record = modelBuilder.Entity<Record>().ToTable("Records");
            record.ComplexProperty(row => row.Indexed).ToJson();
            record.ComplexProperty(row => row.Configured).ToJson().Metadata.ComplexType.SetContainerColumnType("varchar(512)");
            record.ComplexProperty(row => row.Unindexed).ToJson();
            record.ComplexCollection(row => row.Events, events => events.ToJson());
            record.HasIndex(row => row.Indexed, "IX_Records_Indexed");
            record.HasIndex(row => row.Configured, "IX_Records_Configured");
            record.HasIndex(["Events[0].Detail"], MEMBER_INDEX);
        }
    }

    private sealed class UniqueMemberContext : DocumentContext
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Record>().HasIndex(["Events[0].Detail"], MEMBER_INDEX).IsUnique();
        }
    }

    private sealed class Record
    {
        public int Id { get; set; }
        public Document Indexed { get; set; }
        public Document Configured { get; set; }
        public Document Unindexed { get; set; }
        public List<Document> Events { get; set; }
    }

    private sealed class Document
    {
        public string Detail { get; set; }
    }
}
