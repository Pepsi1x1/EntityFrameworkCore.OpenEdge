#nullable enable

using System;
using System.Data;
using System.Data.Odbc;
using System.Text.Json;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration;

/// <summary>Exercises the SQL JSON setter in an isolated, disposable owner.</summary>
[Collection("OpenEdge database")]
public sealed class JsonUpdateFunctionTests : OpenEdgeTestBase
{
    /// <summary>JSON null, SQL NULL and an empty object have distinct meanings after a partial update.</summary>
    [Fact]
    public void UpdatesEscapedMembersWithoutChangingOtherValues()
    {
        string owner = "EFJU_" + Guid.NewGuid().ToString("N")[..20].ToUpperInvariant();
        string table = $"\"{owner}\".\"JsonInputs\"";
        using OdbcConnection connection = new OdbcConnection(base.ConnectionString);
        connection.Open();
        Execute(connection, OpenEdgeJsonUpdateFunctions.CreateSql(owner));
        try
        {
            Execute(connection, $"CREATE TABLE {table} (\"Id\" INTEGER PRIMARY KEY, \"Doc\" VARCHAR(1024))");
            try
            {
                Execute(connection, $"INSERT INTO {table} VALUES (1, '{{}}')");
                Execute(connection, $"INSERT INTO {table} VALUES (2, NULL)");
                Execute(connection, $"INSERT INTO {table} VALUES (3, '{{\"a/b~name\":\"old\",\"other\":[false,1.2500]}}')");
                ExerciseUpdates(connection, owner, table);
            }
            finally
            {
                if (connection.State == ConnectionState.Open)
                {
                    Execute(connection, $"DROP TABLE {table}");
                }
            }
        }
        finally
        {
            if (connection.State == ConnectionState.Open)
            {
                Execute(connection, OpenEdgeJsonUpdateFunctions.DropSql(owner));
            }
        }
    }

    private static void ExerciseUpdates(OdbcConnection connection, string owner, string table)
    {
        DbContextOptions<UpdateContext> options = new DbContextOptionsBuilder<UpdateContext>()
            .UseOpenEdge(connection).EnableServiceProviderCaching(false).Options;
        using UpdateContext context = new UpdateContext(options, owner);
        string replacement = "O'Brien \"quoted\" \\ path\nCafé\t  ";
        int affected = context.Set<Input>().ExecuteUpdate(setters => setters.SetProperty(row => row.Doc!.Text, replacement));
        Assert.Equal(3, affected);
        VerifyDocuments(connection, table, replacement);

        affected = context.Set<Input>().ExecuteUpdate(setters => setters.SetProperty(row => row.Doc!.Text, (string?)null));
        Assert.Equal(3, affected);
        VerifyDocuments(connection, table, null);
    }

    private static void VerifyDocuments(OdbcConnection connection, string table, string? expected)
    {
        using OdbcCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT \"Doc\" FROM {table} ORDER BY \"Id\"";
        using OdbcDataReader reader = command.ExecuteReader();
        Assert.True(reader.Read());
        using JsonDocument empty = JsonDocument.Parse(reader.GetString(0));
        Assert.Equal(expected, empty.RootElement.GetProperty("a/b~name").GetString());
        Assert.True(reader.Read());
        Assert.True(reader.IsDBNull(0));
        Assert.True(reader.Read());
        using JsonDocument present = JsonDocument.Parse(reader.GetString(0));
        Assert.Equal(expected, present.RootElement.GetProperty("a/b~name").GetString());
        Assert.Equal("[false,1.2500]", present.RootElement.GetProperty("other").GetRawText());
        Assert.False(reader.Read());
    }

    private static void Execute(OdbcConnection connection, string sql)
    {
        using OdbcCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed class UpdateContext(DbContextOptions<UpdateContext> options, string owner) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Input>(entity =>
            {
                entity.ToTable("JsonInputs", owner);
                entity.ComplexProperty(row => row.Doc, document =>
                {
                    document.ToJson();
                    document.Metadata.ComplexType.SetContainerColumnType("varchar(1024)");
                    document.Property(payload => payload!.Text).HasJsonPropertyName("a/b~name");
                });
            });
        }
    }

    private sealed class Input
    {
        public int Id { get; set; }
        public Payload? Doc { get; set; }
    }

    private sealed class Payload
    {
        public string? Text { get; set; }
    }
}
