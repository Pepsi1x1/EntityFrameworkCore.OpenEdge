using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Captures translated setters without opening an ODBC connection or executing commands.</summary>
public sealed class OpenEdgePrimitiveUpdateTests
{
    /// <summary>Filter the navigation rows separately from the replacement on the target table.</summary>
    [Fact]
    public void SetsTheSecondIntegerThroughARequiredNavigation()
    {
        CommandCapture capture = new CommandCapture();
        using CollectionContext context = CreateContext(capture);
        context.Set<Owner>().Where(owner => owner.Row.Items.Count >= 2)
            .ExecuteUpdate(setters => setters.SetProperty(owner => owner.Row.Items[1], 99));

        string sql = capture.Sql;
        Assert.Contains("UPDATE", sql);
        Assert.Contains("SET \"Items\" = CASE", sql);
        Assert.Contains("SUBSTRING(", sql);
        Assert.Contains("VARCHAR(11)", sql);
        Assert.Contains("',', 1, 2)", sql);
        Assert.Contains("',', 1, 3)", sql);
        Assert.Contains("WHERE EXISTS", sql);
        Assert.Contains(">= 2", sql);
        Assert.DoesNotContain("EF_JSON_TOKEN", sql);
    }

    /// <summary>Parameter indexes are bounded before offset arithmetic, including Int32 extremes.</summary>
    [Fact]
    public void BoundsTheParameterBeforeLookingForDelimiters()
    {
        CommandCapture capture = new CommandCapture();
        using CollectionContext context = CreateContext(capture);
        int index = int.MaxValue;
        context.Set<Row>().ExecuteUpdate(setters => setters.SetProperty(row => row.Items[index], int.MinValue));

        string sql = capture.Sql;
        Assert.Contains("CASE", sql);
        Assert.Contains("INSTR(", sql);
        Assert.Contains("15997", sql);
        Assert.Contains("ELSE \"Row\".\"Items\"", sql);
    }

    /// <summary>SQL NULL must become a JSON null token inside a nullable integer array.</summary>
    [Fact]
    public void ReplacesANullableInteger()
    {
        CommandCapture capture = new CommandCapture();
        using CollectionContext context = CreateContext(capture);
        context.Set<Row>().ExecuteUpdate(setters => setters.SetProperty(row => row.Readings[0], (int?)null));

        Assert.Contains("SET \"Readings\" = CASE", capture.Sql);
        Assert.Contains("'null'", capture.Sql);
    }

    /// <summary>Strings may contain escaped delimiters and must never be updated by integer token logic.</summary>
    [Fact]
    public void RejectsStringArrays()
    {
        CommandCapture capture = new CommandCapture();
        using CollectionContext context = CreateContext(capture);
        Assert.Throws<InvalidOperationException>(() =>
            context.Set<Row>().ExecuteUpdate(setters => setters.SetProperty(row => row.Labels[1], "a,b")));

        Assert.Empty(capture.Sql);
    }

    /// <summary>Boolean arrays support delimiter queries but require different JSON literals when updated.</summary>
    [Fact]
    public void RejectsBooleanArrays()
    {
        CommandCapture capture = new CommandCapture();
        using CollectionContext context = CreateContext(capture);
        Assert.Throws<InvalidOperationException>(() =>
            context.Set<Row>().ExecuteUpdate(setters => setters.SetProperty(row => row.Flags[0], false)));

        Assert.Empty(capture.Sql);
    }

    /// <summary>Do not lose the first edit when two setters target one JSON array.</summary>
    [Fact]
    public void RejectsMultipleSettersForOneDocument()
    {
        CommandCapture capture = new CommandCapture();
        using CollectionContext context = CreateContext(capture);
        Assert.Throws<InvalidOperationException>(() =>
            context.Set<Row>().ExecuteUpdate(setters => setters.SetProperty(row => row.Items[0], 2).SetProperty(row => row.Items[1], 3)));

        Assert.Empty(capture.Sql);
    }

    private static CollectionContext CreateContext(CommandCapture capture)
    {
        DbContextOptions<CollectionContext> options = new DbContextOptionsBuilder<CollectionContext>()
            .UseOpenEdge("DSN=Offline")
            .AddInterceptors(new SuppressConnection(), capture)
            .Options;
        return new CollectionContext(options);
    }

    private sealed class CollectionContext(DbContextOptions<CollectionContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Owner>().HasOne(owner => owner.Row).WithOne().HasForeignKey<Owner>(owner => owner.RowId);
        }
    }

    private sealed class Owner
    {
        public int Id { get; set; }
        public int RowId { get; set; }
        public Row Row { get; set; }
    }

    private sealed class Row
    {
        public int Id { get; set; }
        public List<int> Items { get; set; } = [];
        public List<int?> Readings { get; set; } = [];
        public List<string> Labels { get; set; } = [];
        public List<bool> Flags { get; set; } = [];
    }

    private sealed class SuppressConnection : DbConnectionInterceptor
    {
        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
            => InterceptionResult.Suppress();
    }

    private sealed class CommandCapture : DbCommandInterceptor
    {
        internal string Sql { get; private set; } = string.Empty;

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
        {
            this.Sql = command.CommandText;
            return InterceptionResult<int>.SuppressWithResult(0);
        }
    }
}
