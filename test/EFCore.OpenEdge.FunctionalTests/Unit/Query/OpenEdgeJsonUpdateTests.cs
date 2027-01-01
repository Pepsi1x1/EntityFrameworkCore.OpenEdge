#nullable enable

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Text.Json;
using EntityFrameworkCore.OpenEdge.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query;

/// <summary>Verifies typed JSON bulk setters without opening a connection or changing any rows.</summary>
public sealed class OpenEdgeJsonUpdateTests
{
    /// <summary>ODBC treats even Java conditional operators as parameter markers in a DDL command.</summary>
    [Fact]
    public void EmitsStandaloneSchemaQualifiedDdl()
    {
        string create = OpenEdgeJsonUpdateFunctions.CreateSql("My\"Owner");
        Assert.StartsWith("CREATE FUNCTION \"My\"\"Owner\".\"EF_JSON_SET\"", create);
        Assert.Contains("RETURN VARCHAR(31994)", create);
        Assert.DoesNotContain("?", create);
        Assert.Equal("DROP FUNCTION \"My\"\"Owner\".\"EF_JSON_SET\"", OpenEdgeJsonUpdateFunctions.DropSql("My\"Owner"));
        Assert.Throws<ArgumentException>(() => OpenEdgeJsonUpdateFunctions.CreateSql("Bad\0Owner"));
    }

    /// <summary>Empty strings are different from null values, and a null source document stays SQL NULL.</summary>
    [Fact]
    public void GuardsTheJavaArgumentsAndEscapesThePropertyName()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        context.Set<Record>().ExecuteUpdate(setters => setters.SetProperty(row => row.Data!.Text, row => row.Title));

        Assert.Contains("\"Docs\".\"EF_JSON_SET\"", capture.Sql);
        Assert.Contains("'/Pa~1b~0label'", capture.Sql);
        Assert.Contains("THEN CAST('Z' AS VARCHAR(1))", capture.Sql);
        Assert.Contains("ELSE CAST('S' AS VARCHAR(1))", capture.Sql);
        Assert.Contains("COALESCE(", capture.Sql);
        Assert.Contains("IS NULL THEN", capture.Sql);
        Assert.Contains("VARCHAR(4096)", capture.Sql);
        Assert.DoesNotContain("WHERE", capture.Sql);
    }

    /// <summary>Parameterized read-modify-write expressions require an explicit predicate on OpenEdge.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PreservesTheRowSetWhenConcatenatingAParameter(bool filtered)
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        IQueryable<Record> records = context.Set<Record>();
        if (filtered)
        {
            records = records.Where(row => row.Id == 42);
        }

        string suffix = "!";
        records.ExecuteUpdate(setters => setters.SetProperty(row => row.Title, row => row.Title + suffix));

        Assert.Contains(" || ", capture.Sql);
        Assert.Equal(suffix, Assert.Single(capture.Values));
        Assert.EndsWith(filtered ? "WHERE \"Records\".\"Id\" = 42" : "WHERE 1 = 1", capture.Sql.TrimEnd());
    }

    /// <summary>Writing a single value does not read a target column and needs no predicate.</summary>
    [Fact]
    public void ReplacesAColumnWithoutReadingItsPreviousValue()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        string title = "new";
        context.Set<Record>().ExecuteUpdate(setters => setters.SetProperty(row => row.Title, title));

        Assert.Equal(title, Assert.Single(capture.Values));
        Assert.DoesNotContain("WHERE", capture.Sql);
    }

    /// <summary>A second setter must compose into the same physical assignment.</summary>
    [Fact]
    public void ComposesNumbersAndBooleanTokens()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        context.Set<Record>().ExecuteUpdate(setters => setters
            .SetProperty(row => row.Data!.Count, -123)
            .SetProperty(row => row.Data!.Enabled, false));

        Assert.Equal(1, capture.Sql.Split("\"Data\" =").Length - 1);
        Assert.Equal(1, capture.Sql.Split("\"EF_JSON_SET\"(").Length - 1);
        Assert.Contains("REPLACE(REPLACE(", capture.Sql);
        Assert.Contains("CHR(31)", capture.Sql);
        Assert.Contains("CHR(30)", capture.Sql);
        Assert.Equal(["-123", "false"], capture.Values);
    }

    /// <summary>Raw control markers and SQL punctuation in user values stay escaped inside the bound token.</summary>
    [Fact]
    public void KeepsEscapedReplacementDataOutsideJavaAndSqlText()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        string input = "O'Brien ? \u001f \u001e";
        context.Set<Record>().ExecuteUpdate(setters => setters.SetProperty(row => row.Data!.Text, input));

        Assert.Matches("REPLACE\\(.*\"EF_JSON_SET\"\\([^?]+\\), CHR\\(31\\), CAST\\(\\? AS VARCHAR\\(31995\\)\\)\\)", capture.Sql);
        Assert.DoesNotContain("Brien", capture.Sql);
        string token = Assert.Single(capture.Values);
        Assert.DoesNotContain("\u001f", token, StringComparison.Ordinal);
        Assert.DoesNotContain("\u001e", token, StringComparison.Ordinal);
        Assert.Equal(input, JsonSerializer.Deserialize<string>(token));
    }

    /// <summary>Both assignment targets share one bounded document and each input has one parameter marker.</summary>
    [Fact]
    public void UpdatesTwoPropertiesOfARequiredDocument()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        context.Set<Record>().ExecuteUpdate(setters => setters
            .SetProperty(row => row.Required.Name, "foo_updated")
            .SetProperty(row => row.Required.Count, 20));

        Assert.Equal(1, capture.Sql.Split("\"EF_JSON_SET\"").Length - 1);
        Assert.Equal(2, capture.Sql.Split("CAST(? AS VARCHAR(31995))").Length - 1);
        Assert.Equal(["\"foo_updated\"", "20"], capture.Values);
        Assert.EndsWith("WHERE 1 = 1", capture.Sql.TrimEnd());
    }

    /// <summary>EF supplies a serialized collection through its native collection parameter converter.</summary>
    [Fact]
    public void BindsACompletePrimitiveCollectionAsOneJsonToken()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        List<int> replacement = [1, 2, 4];
        context.Set<Record>().ExecuteUpdate(setters => setters.SetProperty(row => row.Required.Items, replacement));

        Assert.Contains("'/PItems'", capture.Sql);
        Assert.Equal("[1,2,4]", Assert.Single(capture.Values));
    }

    /// <summary>An array index within structural JSON retains every path segment on its way to the setter.</summary>
    [Fact]
    public void UpdatesOnePrimitiveArrayMember()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        context.Set<Record>().ExecuteUpdate(setters => setters.SetProperty(row => row.Required.Items[1], 99));

        Assert.Contains("'/PItems/I1'", capture.Sql);
        Assert.Equal("99", Assert.Single(capture.Values));
    }

    /// <summary>The parameter for a nested object is already serialized by EF and must not be quoted again.</summary>
    [Fact]
    public void BindsANestedObjectAsOneJsonToken()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        Details replacement = new Details { Text = "new" };
        context.Set<Record>().ExecuteUpdate(setters => setters.SetProperty(row => row.Required.Details, replacement));

        Assert.Contains("'/PDetails'", capture.Sql);
        Assert.Equal("""{"Text":"new"}""", Assert.Single(capture.Values));
    }

    /// <summary>The right-hand side is read from the original row using the lookup function.</summary>
    [Fact]
    public void ReadsAnotherJsonPropertyFromTheSourceDocument()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        context.Set<Record>().ExecuteUpdate(setters => setters.SetProperty(row => row.Data!.Count, row => row.Data!.OtherCount));

        Assert.Contains("\"Docs\".\"EF_JSON_TOKEN\"", capture.Sql);
        Assert.Contains("'/OtherCount'", capture.Sql);
        Assert.Contains("'/PCount'", capture.Sql);
    }

    /// <summary>An unbounded JSON document is never cast to a bounded SQL function argument.</summary>
    [Fact]
    public void RejectsPartialUpdatesToAnUnboundedClob()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => context.Set<Record>()
            .ExecuteUpdate(setters => setters.SetProperty(row => row.Archive.Text, "replacement")));

        InvalidOperationException cause = Assert.IsType<InvalidOperationException>(failure.InnerException);
        Assert.Contains("partial updates", cause.Message);
        Assert.Empty(capture.Sql);
    }

    /// <summary>Reading an unbounded source into a bounded SQL argument could lose part of the original value.</summary>
    [Fact]
    public void RejectsUnboundedClobReplacements()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => context.Set<Record>()
            .ExecuteUpdate(setters => setters.SetProperty(row => row.Data!.Text, row => row.Transcript)));

        InvalidOperationException cause = Assert.IsType<InvalidOperationException>(failure.InnerException);
        Assert.Contains("partial updates", cause.Message);
        Assert.Empty(capture.Sql);
    }

    /// <summary>Escaping a string can exceed the maximum input size even when the source value fits.</summary>
    [Fact]
    public void RejectsOversizedEncodedReplacementsBeforeBinding()
    {
        WriteCapture capture = new WriteCapture();
        using DocumentContext context = CreateContext(capture);
        string replacement = new string('\n', 16000);
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => context.Set<Record>()
            .ExecuteUpdate(setters => setters.SetProperty(row => row.Required.Name, replacement)));

        Assert.Contains("VARCHAR limit", failure.GetBaseException().Message);
        Assert.Empty(capture.Sql);
    }

    private static DocumentContext CreateContext(WriteCapture capture)
    {
        DbContextOptions<DocumentContext> options = new DbContextOptionsBuilder<DocumentContext>()
            .UseOpenEdge("DSN=Offline").AddInterceptors(capture).Options;
        return new DocumentContext(options);
    }

    private sealed class DocumentContext(DbContextOptions<DocumentContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Record>(entity =>
            {
                entity.ToTable("Records", "Docs");
                entity.Property(row => row.Transcript).HasColumnType("clob");
                entity.ComplexProperty(row => row.Data, data =>
                {
                    data.ToJson();
                    data.Metadata.ComplexType.SetContainerColumnType("varchar(4096)");
                    data.Property(document => document!.Text).HasJsonPropertyName("a/b~label");
                });
                entity.ComplexProperty(row => row.Archive, archive => archive.ToJson());
                entity.ComplexProperty(row => row.Required, required =>
                {
                    required.ToJson();
                    required.Metadata.ComplexType.SetContainerColumnType("varchar(31994)");
                    required.ComplexProperty(document => document.Details);
                });
            });
        }
    }

    private sealed class Record
    {
        public int Id { get; set; }
        public string? Title { get; set; }
        public string? Transcript { get; set; }
        public Document? Data { get; set; }
        public required Document Archive { get; set; }
        public required Container Required { get; set; }
    }

    private sealed class Container
    {
        public required string Name { get; set; }
        public int Count { get; set; }
        public List<int> Items { get; set; } = [];
        public required Details Details { get; set; }
    }

    private sealed class Details
    {
        public required string Text { get; set; }
    }

    private sealed class Document
    {
        public string? Text { get; set; }
        public bool Enabled { get; set; }
        public int Count { get; set; }
        public int OtherCount { get; set; }
    }

    private sealed class WriteCapture : IDbCommandInterceptor, IDbConnectionInterceptor
    {
        internal string Sql { get; private set; } = string.Empty;
        internal List<string> Values { get; } = [];

        public InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
            => InterceptionResult.Suppress();

        public InterceptionResult<int> NonQueryExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
        {
            this.Sql = command.CommandText;
            foreach (DbParameter parameter in command.Parameters)
            {
                this.Values.Add(Assert.IsType<string>(parameter.Value));
            }

            return InterceptionResult<int>.SuppressWithResult(0);
        }
    }
}
