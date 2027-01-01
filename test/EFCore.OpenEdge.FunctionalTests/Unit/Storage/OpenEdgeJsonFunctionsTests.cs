using System;
using System.Linq;
using EntityFrameworkCore.OpenEdge.Storage;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage;

/// <summary>Checks the SQL generated for the optional Java JSON function without a database.</summary>
public sealed class OpenEdgeJsonFunctionsTests
{
    /// <summary>Creation and removal must delimit the same owner, including embedded quotes.</summary>
    [Fact]
    public void SchemaIsOneDelimitedIdentifierInBothStatements()
    {
        const string OWNER = "billing\"west";
        string create = OpenEdgeJsonFunctions.CreateSql(OWNER);
        string drop = OpenEdgeJsonFunctions.DropSql(OWNER);

        Assert.StartsWith("CREATE FUNCTION \"billing\"\"west\".\"EF_JSON_TOKEN\" (doc VARCHAR(31994), pointer VARCHAR(31995))", create);
        Assert.Contains("RETURN VARCHAR(31995)", create);
        Assert.DoesNotContain("?", create);
        Assert.Equal("DROP FUNCTION \"billing\"\"west\".\"EF_JSON_TOKEN\"", drop);
    }

    /// <summary>The ODBC escape scanner sees SQL quotes even in Java line comments.</summary>
    [Fact]
    public void FunctionBodyKeepsSqlQuotesBalanced()
    {
        string create = OpenEdgeJsonFunctions.CreateSql("Support");
        string[] lines = create.Split('\n');

        Assert.All(lines, line => Assert.Equal(0, line.Count(character => character == '\'') % 2));
    }

    /// <summary>Invalid owners must fail before either statement can run.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad\0name")]
    [InlineData("123456789012345678901234567890123")]
    public void InvalidSchemaIsRejected(string schema)
    {
        Assert.Throws<ArgumentException>(() => OpenEdgeJsonFunctions.CreateSql(schema));
        Assert.Throws<ArgumentException>(() => OpenEdgeJsonFunctions.DropSql(schema));
    }
}
