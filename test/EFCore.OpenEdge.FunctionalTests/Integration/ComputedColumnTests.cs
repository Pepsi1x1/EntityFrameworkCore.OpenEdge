using System;
using System.Collections.Generic;
using System.Data.Odbc;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration;

/// <summary>Checks database-maintained values, including changes from outside EF.</summary>
[Collection("OpenEdge database")]
public sealed class ComputedColumnTests : OpenEdgeTestBase
{
    /// <summary>Every row is calculated by OpenEdge on insert and recalculated on update.</summary>
    [Fact]
    public void ComputesDirectSqlChangesAndCleansUpWithTheTable()
    {
        string suffix = Guid.NewGuid().ToString("N")[..12];
        string owner = $"EFC_{suffix}";
        string name = $"\"{owner}\".\"Line\"";
        DbContextOptions options = new DbContextOptionsBuilder().UseOpenEdge(base.ConnectionString).Options;
        using DbContext context = new DbContext(options);
        IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
        MigrationBuilder migration = new MigrationBuilder("EntityFrameworkCore.OpenEdge");
        migration.CreateTable(
            name: "Line", schema: owner,
            columns: table => new
            {
                Quantity = table.Column<int>(),
                Price = table.Column<int>(),
                Total = table.Column<int>(computedColumnSql: "\"Price\" * \"Quantity\"", stored: true),
                NextPrice = table.Column<int>(computedColumnSql: "\"Price\" + 1")
            });
        IReadOnlyList<MigrationCommand> commands = generator.Generate(migration.Operations);
        using OdbcConnection connection = new OdbcConnection(base.ConnectionString);
        connection.Open();

        // Reusing the same trigger names also checks that DROP TABLE retires both triggers.
        for (int cycle = 0; cycle < 2; cycle++)
        {
            Execute(connection, commands[0].CommandText);
            try
            {
                for (int index = 1; index < commands.Count; index++)
                {
                    Execute(connection, commands[index].CommandText);
                }

                Execute(connection, $"INSERT INTO {name} (\"Quantity\", \"Price\") VALUES (3, 5)");
                AssertValues(connection, name, 15, 6);
                Execute(connection, $"UPDATE {name} SET \"Price\" = 7, \"Total\" = -1");
                AssertValues(connection, name, 21, 8);
                Execute(connection, $"UPDATE {name} SET \"NextPrice\" = 0");
                AssertValues(connection, name, 21, 8);
            }
            finally
            {
                Execute(connection, $"DROP TABLE {name}");
            }
        }
    }

    private static void AssertValues(OdbcConnection connection, string table, int total, int nextPrice)
    {
        using OdbcCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT \"Total\", \"NextPrice\" FROM {table}";
        using OdbcDataReader reader = command.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal(total, reader.GetInt32(0));
        Assert.Equal(nextPrice, reader.GetInt32(1));
        Assert.False(reader.Read());
    }

    private static void Execute(OdbcConnection connection, string sql)
    {
        using OdbcCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
