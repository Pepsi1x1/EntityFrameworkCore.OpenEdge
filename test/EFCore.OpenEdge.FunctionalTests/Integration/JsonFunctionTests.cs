#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Odbc;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration;

/// <summary>Executes the optional JSON lookup function on a Java-enabled OpenEdge SQL broker.</summary>
[Collection("OpenEdge database")]
public sealed class JsonFunctionTests : OpenEdgeTestBase
{
    /// <summary>Installs the function once, then checks scalar, container, missing and malformed inputs.</summary>
    [Fact]
    public void LookupResolvesJsonPointersAndPreservesValueRepresentations()
    {
        string suffix = Guid.NewGuid().ToString("N")[..20].ToUpperInvariant();
        string owner = $"EFJ_{suffix}";
        string table = $"\"{owner}\".\"JsonInputs\"";
        string function = $"\"{owner}\".\"{OpenEdgeJsonFunctions.FUNCTION_NAME}\"";
        using OdbcConnection connection = new OdbcConnection(base.ConnectionString);
        connection.Open();

        string create = OpenEdgeJsonFunctions.CreateSql(owner);
        Execute(connection, create);
        try
        {
            // Bind data through INSERT because this driver rejects parameters in SELECT lists.
            Execute(connection, $"CREATE TABLE {table} (\"Id\" INTEGER PRIMARY KEY, \"Doc\" VARCHAR(1024), \"Path\" VARCHAR(1024))");
            try
            {
                (string? Document, string? Pointer, string? Expected)[] cases = CreateCases();
                InsertCases(connection, table, cases);
                VerifyLookups(connection, table, function, cases);
                VerifyDistinctCounts(connection, table, owner);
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
                string drop = OpenEdgeJsonFunctions.DropSql(owner);
                Execute(connection, drop);
            }
        }
    }

    private static (string? Document, string? Pointer, string? Expected)[] CreateCases()
    {
        string nested = new string('[', 128) + "7" + new string(']', 128);
        string path = string.Concat(Enumerable.Repeat("/0", 128));
        return
        [
            ("""{"a/b":{"~name":[false,1.2500e-5]}}""", "/a~1b/~0name/1", "1.2500e-5"),
            ("""{"~1":"literal"}""", "/~01", "literal"),
            ("""{"":true}""", "/", "1"),
            ("""{"a\"b":{"\u006b":"Caf\u00e9\n\"quoted\"\\\/"}}""", "/a\"b/k", "Café\n\"quoted\"\\/"),
            ("""[{},{"items":[0,false]}]""", "/1/items/1", "0"),
            ("""{"value":-12345678901234567890.1200E+07}""", "/value", "-12345678901234567890.1200E+07"),
            ("""{"value": [1, {"a": 2}]}""", "/value", """[1, {"a": 2}]"""),
            ("""[{"label":"}"}]""", "/0", """{"label":"}"}"""),
            ("""[{"a":1,"b":["x",true]},{"b":["\u0078",true],"a":1.00},{"a":1,"b":[true,"x"]}]""", "^", "101"),
            ("""{"a/b":[{"x":null},{},{"x":null}]}""", "^/a~1b", "110"),
            ("""[{"0":1},[1],{},[],{},[1]]""", "^", "111100"),
            ("""[1,"1",true,1.0,0,-0,false,null,null]""", "^", "111010110"),
            ("""[{"k":1,"k":2}]""", "^", null),
            ("""{"n":null}""", "+/Pn", "1"),
            ("""{}""", "+/Pn", "0"),
            ("""{"a/b":[{"~":null}]}""", "+/Pa~1b/I0/P~0", "1"),
            ("""{"0":"zero"}""", "+/I0", "0"),
            ("""[1]""", "+/P0", "0"),
            ("""null""", "+", "1"),
            ("""{"n":null} invalid""", "+/Pn", null),
            ("""{"key":"value"}""", "", """{"key":"value"}"""),
            ("""{"key":null}""", "/key", null),
            ("""{"key":1}""", "/missing", null),
            ("[1]", "/01", null),
            ("[1]", "/1", null),
            ("""{"~2":42}""", "/~2", null),
            ("""{"key":1,"key":2}""", "/key", null),
            ("""{"key":1,}""", "/key", null),
            ("""{"key":"\u0G00"}""", "/key", null),
            ("""{"key":1} trailing""", "/key", null),
            ("1e+", "", null),
            (null, "/key", null),
            ("[1]", null, null),
            (nested, path, "7"),
            ($"[{nested}]", path + "/0", null),
            ("""[{"a":[{"n":1},{"n":3}]}]""", "$MX:0:2/a/n", "3"),
            ("""[{"a":[{"n":-4},{"n":-1}]},{"a":[{"n":8}]}]""", "$MX:0:2/a/n", "7"),
            ("""{"r/x":[{"b~":[{"n":-9},{"n":3}]},{"b~":[{"n":-4}]}]}""", "$MN:1:3/r~1x/b~0/n", "-13"),
            ("""[{"a":[]},{"a":[{},null,{"n":null}]}]""", "$MX:0:2/a/n", "0"),
            ("""[{"a":[{"n":9223372036854775807}]},{"a":[{"n":1}]}]""", "$MX:0:2/a/n", "9223372036854775808"),
            ("""[{"a":[]},{"a":null},{},null,{"a":[]}]""", "^C:0/a", "2"),
            ("""[{"a":[1,2]},{"a":[2,1]},{"a":[1,2]}]""", "^C:0/a", "2"),
            ("""{"x/y":[{"a":{"~":[{"m":1,"n":2}]},"b":0},{"a":{"~":[{"n":2,"m":1.0}]},"b":9}]}""", "^C:1/x~1y/a/~0", "1"),
            ("""[{"a":[]},{"a":[null]},{"a":null}]""", "^C:0/a", "3"),
            ("""{"items":[]}""", "^C:1/items/a", "0"),
            ("""{}""", "^C:1/items/a", "0")
        ];
    }

    private static void InsertCases(
        OdbcConnection connection, string table, (string? Document, string? Pointer, string? Expected)[] cases)
    {
        using OdbcCommand insert = connection.CreateCommand();
        insert.CommandText = $"INSERT INTO {table} (\"Id\", \"Doc\", \"Path\") VALUES (?, ?, ?)";
        OdbcParameter id = insert.Parameters.Add("id", OdbcType.Int);
        OdbcParameter document = insert.Parameters.Add("document", OdbcType.VarChar, 1024);
        OdbcParameter pointer = insert.Parameters.Add("pointer", OdbcType.VarChar, 1024);
        for (int index = 0; index < cases.Length; index++)
        {
            id.Value = index;
            document.Value = (object?)cases[index].Document ?? DBNull.Value;
            pointer.Value = (object?)cases[index].Pointer ?? DBNull.Value;
            insert.ExecuteNonQuery();
        }
    }

    private static void VerifyLookups(
        OdbcConnection connection, string table, string function, (string? Document, string? Pointer, string? Expected)[] cases)
    {
        using OdbcCommand lookup = connection.CreateCommand();
        // OpenEdge may marshal NULL before invoking Java on a multirow read.
        // Keep the SQL NULL inputs in this batch and guard them as generated queries do.
        lookup.CommandText = $"""
            SELECT "Id", SUBSTRING(NULLIF(CASE WHEN "Doc" IS NULL OR "Path" IS NULL THEN '0'
                ELSE {function}(COALESCE("Doc", CAST('null' AS VARCHAR(1024))),
                                COALESCE("Path", CAST('' AS VARCHAR(1024)))) END, '0'), 2)
            FROM {table} ORDER BY "Id"
            """;
        using OdbcDataReader reader = lookup.ExecuteReader();
        for (int index = 0; index < cases.Length; index++)
        {
            Assert.True(reader.Read());
            int id = reader.GetInt32(0);
            string? actual = reader.IsDBNull(1) ? null : reader.GetString(1);
            Assert.Equal((index, cases[index].Expected), (id, actual));
        }

        Assert.False(reader.Read());
    }

    private static void VerifyDistinctCounts(OdbcConnection connection, string table, string owner)
    {
        (string? Document, int Expected)[] cases =
        [
            (null, 0),
            ("{}", 0),
            ("""{"Items":null}""", 0),
            ("""{"Items":[]}""", 0),
            ("""{"Items":[{"Value":1},{"Value":1}]}""", 1),
            ("""{"Items":[{"Value":1},{"Value":2},{"Value":1.0}]}""", 2)
        ];

        // Leave the original lookup batch intact and query these inputs through
        // EF so the composed mask expression and SQL-null guard are exercised.
        using OdbcCommand insert = connection.CreateCommand();
        insert.CommandText = $"INSERT INTO {table} (\"Id\", \"Doc\") VALUES (?, ?)";
        OdbcParameter id = insert.Parameters.Add("id", OdbcType.Int);
        OdbcParameter document = insert.Parameters.Add("document", OdbcType.VarChar, 1024);
        for (int index = 0; index < cases.Length; index++)
        {
            id.Value = index - cases.Length;
            document.Value = (object?)cases[index].Document ?? DBNull.Value;
            insert.ExecuteNonQuery();
        }

        DbContextOptions<CountContext> options = new DbContextOptionsBuilder<CountContext>()
            .UseOpenEdge(connection).Options;
        using CountContext context = new CountContext(options, owner);
        int[] counts = context.Set<Input>().Where(input => input.Id < 0).OrderBy(input => input.Id)
            .Select(input => input.Doc!.Items.Distinct().Count()).ToArray();
        Assert.Equal(cases.Select(value => value.Expected), counts);
    }

    private sealed class CountContext(DbContextOptions<CountContext> options, string owner) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Input>(entity =>
            {
                entity.ToTable("JsonInputs", owner);
                entity.OwnsOne(input => input.Doc, document =>
                {
                    document.ToJson();
                    document.OwnedEntityType.SetContainerColumnType("varchar(1024)");
                    document.OwnsMany(value => value.Items);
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
        public List<Item> Items { get; set; } = [];
    }

    private sealed class Item
    {
        public decimal Value { get; set; }
    }

    private static void Execute(OdbcConnection connection, string statement)
    {
        using OdbcCommand command = connection.CreateCommand();
        command.CommandText = statement;
        command.ExecuteNonQuery();
    }
}
