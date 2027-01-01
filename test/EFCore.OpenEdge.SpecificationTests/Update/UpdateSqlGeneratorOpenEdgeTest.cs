using System;
using System.Text;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Update;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Update;

/// <summary>Checks the SQL emitted for EF's modification commands and sequence operations.</summary>
public sealed class UpdateSqlGeneratorOpenEdgeTest : UpdateSqlGeneratorTestBase
{
    private const string INSERT_WITH_KEY = """
        INSERT INTO "dbo"."Ducks" ("Id", "Name", "Quacks", "ConcurrencyToken")
        VALUES (?, ?, ?, ?)
        """;

    private const string INSERT_WITHOUT_KEY = """
        INSERT INTO "dbo"."Ducks" ("Name", "Quacks", "ConcurrencyToken")
        VALUES (?, ?, ?)
        """;

    private const string INSERT_DEFAULTS = """
        INSERT INTO "dbo"."Ducks"
        DEFAULT VALUES
        """;

    private const string UPDATE = """
        UPDATE "dbo"."Ducks" SET "Name" = ?, "Quacks" = ?, "ConcurrencyToken" = ?
        WHERE "Id" = ?
        """;

    private const string DELETE = """
        DELETE FROM "dbo"."Ducks"
        WHERE "Id" = ?
        """;

    private const string CONCURRENCY_CHECK = " AND \"ConcurrencyToken\" IS NULL";

    protected override TestHelpers TestHelpers => OpenEdgeTestHelpers.Instance;

    // OpenEdge reports the affected count through ODBC ExecuteNonQuery.
    protected override string RowsAffected => string.Empty;

    protected override IUpdateSqlGenerator CreateSqlGenerator()
    {
        IServiceProvider services = this.TestHelpers.CreateContextServices();
        return services.GetRequiredService<IUpdateSqlGenerator>();
    }

    protected override void AppendDeleteOperation_creates_full_delete_command_text_verification(StringBuilder stringBuilder)
        => AssertCommand(DELETE, stringBuilder);

    protected override void AppendDeleteOperation_creates_full_delete_command_text_with_concurrency_check_verification(
        StringBuilder stringBuilder)
        => AssertCommand(DELETE + CONCURRENCY_CHECK, stringBuilder);

    /// <inheritdoc />
    public override void AppendInsertOperation_appends_insert_and_select_rowcount_if_no_store_generated_columns_exist_or_conditions_exist()
    {
        // The relational baseline uses named parameters and a trailing semicolon.
        // The OpenEdge driver binds by position and expects one unterminated statement.
        StringBuilder sql = new StringBuilder();
        IModificationCommand command = base.CreateInsertCommand(identityKey: false, isComputed: false);
        IUpdateSqlGenerator generator = this.CreateSqlGenerator();

        ResultSetMapping mapping = generator.AppendInsertOperation(sql, command, 0, out bool requiresTransaction);

        AssertCommand(INSERT_WITH_KEY, sql);
        Assert.Equal(ResultSetMapping.NoResults, mapping);
        Assert.False(requiresTransaction);
    }

    protected override void AppendInsertOperation_for_store_generated_columns_but_no_identity_verification(
        StringBuilder stringBuilder)
        => AssertCommand(INSERT_WITH_KEY, stringBuilder);

    protected override void AppendInsertOperation_insert_if_store_generated_columns_exist_verification(
        StringBuilder stringBuilder)
        => AssertCommand(INSERT_WITHOUT_KEY, stringBuilder);

    protected override void AppendInsertOperation_for_only_identity_verification(StringBuilder stringBuilder)
        => AssertCommand(INSERT_WITHOUT_KEY, stringBuilder);

    protected override void AppendInsertOperation_for_all_store_generated_columns_verification(StringBuilder stringBuilder)
        => AssertCommand(INSERT_DEFAULTS, stringBuilder);

    protected override void AppendInsertOperation_for_only_single_identity_columns_verification(StringBuilder stringBuilder)
        => AssertCommand(INSERT_DEFAULTS, stringBuilder);

    protected override void AppendUpdateOperation_if_store_generated_columns_exist_verification(StringBuilder stringBuilder)
        => AssertCommand(UPDATE + CONCURRENCY_CHECK, stringBuilder);

    protected override void AppendUpdateOperation_if_store_generated_columns_dont_exist_verification(StringBuilder stringBuilder)
        => AssertCommand(UPDATE, stringBuilder);

    protected override void AppendUpdateOperation_appends_where_for_concurrency_token_verification(StringBuilder stringBuilder)
        => AssertCommand(UPDATE + CONCURRENCY_CHECK, stringBuilder);

    protected override void AppendUpdateOperation_for_computed_property_verification(StringBuilder stringBuilder)
        => AssertCommand(UPDATE, stringBuilder);

    /// <inheritdoc />
    public override void GenerateNextSequenceValueOperation_returns_statement_with_sanitized_sequence()
    {
        IUpdateSqlGenerator generator = this.CreateSqlGenerator();
        string sql = generator.GenerateNextSequenceValueOperation("sequence\"; --", null);

        Assert.Equal("SELECT \"PUB\".\"sequence\"\"; --\".NEXTVAL FROM SYSPROGRESS.SYSCALCTABLE", sql);

        string qualified = generator.GenerateNextSequenceValueOperation("sequence\"; --", "owner\"; --");
        Assert.Equal("SELECT \"owner\"\"; --\".\"sequence\"\"; --\".NEXTVAL FROM SYSPROGRESS.SYSCALCTABLE", qualified);
    }

    /// <inheritdoc />
    public override void GenerateNextSequenceValueOperation_correctly_handles_schemas()
    {
        IUpdateSqlGenerator generator = this.CreateSqlGenerator();
        string sql = generator.GenerateNextSequenceValueOperation("mysequence", "dbo");

        Assert.Equal("SELECT \"dbo\".\"mysequence\".NEXTVAL FROM SYSPROGRESS.SYSCALCTABLE", sql);
    }

    private static void AssertCommand(string expected, StringBuilder command)
    {
        string baseline = expected.ReplaceLineEndings() + Environment.NewLine;
        string actual = command.ToString();
        Assert.Equal(baseline, actual);
    }
}
