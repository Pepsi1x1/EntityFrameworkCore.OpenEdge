#nullable enable

using System;
using System.Data.Odbc;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.Storage;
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
            }
            finally
            {
                Execute(connection, $"DROP TABLE {table}");
            }
        }
        finally
        {
            string drop = OpenEdgeJsonFunctions.DropSql(owner);
            Execute(connection, drop);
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
            ($"[{nested}]", path + "/0", null)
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
        lookup.CommandText = $"SELECT \"Id\", SUBSTRING(NULLIF({function}(\"Doc\", \"Path\"), '0'), 2) FROM {table} ORDER BY \"Id\"";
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

    private static void Execute(OdbcConnection connection, string statement)
    {
        using OdbcCommand command = connection.CreateCommand();
        command.CommandText = statement;
        command.ExecuteNonQuery();
    }
}
