using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Checks calculated column DDL without installing triggers.</summary>
public sealed class OpenEdgeComputedColumnTests
{
    /// <summary>Resolves quoted identifiers to positions without copying their contents into Java.</summary>
    [Fact]
    public void EmitsOneTriggerPairWithoutMutatingTheMigration()
    {
        using DbContext context = CreateContext();
        IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
        CreateTableOperation table = CreateTable();
        const string EXPRESSION = "\"Quantity\"\"quoted\" * Price";
        table.Columns[0].ComputedColumnSql = EXPRESSION;
        table.Columns.Add(Column("Discounted", "Price - 4"));
        IReadOnlyList<MigrationCommand> commands = generator.Generate([table]);

        Assert.Equal(3, commands.Count);
        Assert.Contains("CREATE TABLE \"Shop\".\"Sales records\"", commands[0].CommandText);
        Assert.Contains("BEFORE INSERT ON \"Shop\".\"Sales records\"", commands[1].CommandText);
        Assert.Contains("BEFORE UPDATE ON \"Shop\".\"Sales records\"", commands[2].CommandText);
        for (int index = 1; index < commands.Count; index++)
        {
            string sql = commands[index].CommandText;
            Assert.Contains("NEWROW.setValue(1, Integer.valueOf(Math.multiplyExact(", sql);
            Assert.Contains("NEWROW.getValue(2, INTEGER)", sql);
            Assert.Contains("NEWROW.getValue(3, INTEGER)", sql);
            Assert.Contains("NEWROW.setValue(4, Integer.valueOf(Math.subtractExact(", sql);
            Assert.DoesNotContain("Quantity", sql);
            Assert.DoesNotContain("Price", sql);
        }

        Assert.Equal(EXPRESSION, table.Columns[0].ComputedColumnSql);
        Assert.Null(table.Columns[0].DefaultValue);
        IReadOnlyList<MigrationCommand> repeated = generator.Generate([table]);
        Assert.Equal(commands[1].CommandText, repeated[1].CommandText);
    }

    /// <summary>Arbitrary SQL, unknown names and computed dependencies must fail before execution.</summary>
    [Theory]
    [InlineData("Price + 1); anotherStatement();")]
    [InlineData("Price + Missing")]
    [InlineData("Total + 1")]
    [InlineData("Price + 2147483648")]
    [InlineData("Price / 2")]
    public void RejectsUnsupportedDefinitions(string sql)
    {
        using DbContext context = CreateContext();
        IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
        CreateTableOperation table = CreateTable();
        table.Columns[0].ComputedColumnSql = sql;
        Assert.Throws<NotSupportedException>(() => generator.Generate([table]));
    }

    /// <summary>Virtual column and nullable operand semantics cannot be replaced by required stored arithmetic.</summary>
    [Fact]
    public void PreservesNullabilityAndStorageRequirements()
    {
        using DbContext context = CreateContext();
        IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
        CreateTableOperation table = CreateTable();
        table.Columns[0].IsStored = false;
        Assert.Throws<NotSupportedException>(() => generator.Generate([table]));
        table.Columns[0].IsStored = true;
        table.Columns[2].IsNullable = true;
        Assert.Throws<NotSupportedException>(() => generator.Generate([table]));
    }

    private static CreateTableOperation CreateTable()
        => new CreateTableOperation
        {
            Name = "Sales records",
            Schema = "Shop",
            Columns = { Column("Total", "Price + 1"), Column("Quantity\"quoted"), Column("Price") }
        };

    private static AddColumnOperation Column(string name, string expression = null)
        => new AddColumnOperation
        {
            Name = name, Schema = "Shop", Table = "Sales records", ClrType = typeof(int),
            ColumnType = "integer", ComputedColumnSql = expression
        };

    private static DbContext CreateContext()
    {
        DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge("DSN=Offline").Options;
        return new DbContext(options);
    }
}
