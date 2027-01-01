using System;
using System.Linq;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.NetTopologySuite;
using EntityFrameworkCore.OpenEdge.NetTopologySuite.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using NetTopologySuite.Geometries;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Checks SQL generation using registered OpenEdge migration services.</summary>
public sealed class MigrationsSqlGeneratorOpenEdgeTest : MigrationsSqlGeneratorTestBase
{
    /// <summary>Builds the provider services used for SQL generation.</summary>
    public MigrationsSqlGeneratorOpenEdgeTest()
        : base(OpenEdgeTestHelpers.Instance, new ServiceCollection().AddEntityFrameworkOpenEdgeNetTopologySuite(),
            new DbContextOptionsBuilder().UseOpenEdge("DSN=MigrationSql").UseOpenEdgeNetTopologySuite().Options)
    {
    }

    protected override string GetGeometryCollectionStoreType() => "blob(1073741823)";

    /// <summary>Checks that the seeded BLOB contains EF's complete geometry collection and spatial reference.</summary>
    public override void InsertDataOperation_all_args_spatial()
    {
        base.InsertDataOperation_all_args_spatial();

        Assert.Contains("x'", base.Sql);
        int start = base.Sql.IndexOf("x'", StringComparison.Ordinal) + 2;
        int end = base.Sql.IndexOf('\'', start);
        ReadOnlySpan<char> hex = base.Sql.AsSpan(start, end - start);
        byte[] bytes = Convert.FromHexString(hex);
        GeometryCollection collection = OpenEdgeGeometryBinary.Read<GeometryCollection>(bytes);
        Assert.Equal(4326, collection.SRID);
        Assert.Collection(collection.Geometries,
            geometry => Assert.IsType<LineString>(geometry),
            geometry => Assert.IsType<LineString>(geometry),
            geometry => Assert.IsType<MultiPoint>(geometry),
            geometry => Assert.IsType<Polygon>(geometry),
            geometry => Assert.IsType<Polygon>(geometry),
            geometry => Assert.IsType<Point>(geometry),
            geometry => Assert.IsType<MultiLineString>(geometry),
            geometry => Assert.IsType<MultiPolygon>(geometry));
    }

    /// <inheritdoc />
    public override void AddColumnOperation_without_column_type()
    {
        base.AddColumnOperation_without_column_type();
        base.AssertSql("ALTER TABLE \"People\" ADD \"Alias\" VARCHAR(31995) NOT NULL");
    }

    /// <inheritdoc />
    public override void AddColumnOperation_with_unicode_overridden()
    {
        base.AddColumnOperation_with_unicode_overridden();
        base.AssertSql("ALTER TABLE \"Person\" ADD \"Name\" VARCHAR(31995) NULL");
    }

    /// <inheritdoc />
    public override void AddColumnOperation_with_unicode_no_model()
    {
        base.AddColumnOperation_with_unicode_no_model();
        base.AssertSql("ALTER TABLE \"Person\" ADD \"Name\" VARCHAR(31995) NULL");
    }

    /// <inheritdoc />
    public override void AddColumnOperation_with_fixed_length_no_model()
    {
        base.AddColumnOperation_with_fixed_length_no_model();
        base.AssertSql("ALTER TABLE \"Person\" ADD \"Name\" CHAR(100) NULL");
    }

    /// <inheritdoc />
    public override void AddColumnOperation_with_maxLength_overridden()
    {
        base.AddColumnOperation_with_maxLength_overridden();
        base.AssertSql("ALTER TABLE \"Person\" ADD \"Name\" VARCHAR(32) NULL");
    }

    /// <inheritdoc />
    public override void AddColumnOperation_with_maxLength_no_model()
    {
        base.AddColumnOperation_with_maxLength_no_model();
        base.AssertSql("ALTER TABLE \"Person\" ADD \"Name\" VARCHAR(30) NULL");
    }

    /// <inheritdoc />
    public override void AddColumnOperation_with_precision_and_scale_overridden()
    {
        base.AddColumnOperation_with_precision_and_scale_overridden();
        base.AssertSql("ALTER TABLE \"Person\" ADD \"Pi\" decimal(15,10) NOT NULL");
    }

    /// <inheritdoc />
    public override void AddColumnOperation_with_precision_and_scale_no_model()
    {
        base.AddColumnOperation_with_precision_and_scale_no_model();
        base.AssertSql("ALTER TABLE \"Person\" ADD \"Pi\" decimal(20,7) NOT NULL");
    }

    /// <inheritdoc />
    public override void AddForeignKeyOperation_without_principal_columns()
    {
        base.AddForeignKeyOperation_without_principal_columns();
        base.AssertSql("ALTER TABLE \"People\" ADD FOREIGN KEY (\"SpouseId\") REFERENCES \"People\"");
    }

    /// <inheritdoc />
    public override void AlterColumnOperation_without_column_type()
    {
        base.AlterColumnOperation_without_column_type();
        Assert.Contains("ALTER TABLE \"People\" ALTER COLUMN \"LuckyNumber\"", base.Sql);
        Assert.Contains("INTEGER", base.Sql, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public override void RenameTableOperation_legacy()
    {
        base.RenameTableOperation_legacy();
        base.AssertSql("ALTER TABLE \"dbo\".\"People\" RENAME TO \"Person\"");
    }

    /// <inheritdoc />
    public override void RenameTableOperation()
    {
        base.RenameTableOperation();
        base.AssertSql("ALTER TABLE \"dbo\".\"People\" RENAME TO \"Person\"");
    }

    /// <inheritdoc />
    public override void SqlOperation()
    {
        base.SqlOperation();
        base.AssertSql("-- I <3 DDL");
    }

    /// <inheritdoc />
    public override void InsertDataOperation_required_args()
    {
        base.InsertDataOperation_required_args();
        base.AssertSql(
            """
            INSERT INTO "dbo"."People" ("First Name")
            VALUES ('John')
            """);
    }

    /// <inheritdoc />
    public override void InsertDataOperation_required_args_composite()
    {
        base.InsertDataOperation_required_args_composite();
        base.AssertSql(
            """
            INSERT INTO "dbo"."People" ("First Name", "Last Name")
            VALUES ('John', 'Snow')
            """);
    }

    /// <inheritdoc />
    public override void InsertDataOperation_required_args_multiple_rows()
    {
        base.InsertDataOperation_required_args_multiple_rows();
        base.AssertSql(
            """
            INSERT INTO "dbo"."People" ("First Name")
            VALUES ('John')
            GO

            INSERT INTO "dbo"."People" ("First Name")
            VALUES ('Daenerys')
            """);
    }

    /// <inheritdoc />
    public override void InsertDataOperation_throws_for_unsupported_column_types()
    {
        base.InsertDataOperation_throws_for_unsupported_column_types();
        Assert.Null(base.Sql);
    }

    /// <inheritdoc />
    public override void DeleteDataOperation_all_args()
    {
        base.DeleteDataOperation_all_args();
        base.AssertSql(
            """
            DELETE FROM "People"
            WHERE "First Name" = 'Hodor'
            GO

            DELETE FROM "People"
            WHERE "First Name" = 'Daenerys'
            GO

            DELETE FROM "People"
            WHERE "First Name" = 'John'
            GO

            DELETE FROM "People"
            WHERE "First Name" = 'Arya'
            GO

            DELETE FROM "People"
            WHERE "First Name" = 'Harry'
            """);
    }

    /// <inheritdoc />
    public override void DeleteDataOperation_all_args_composite()
    {
        base.DeleteDataOperation_all_args_composite();
        base.AssertSql(
            """
            DELETE FROM "People"
            WHERE "First Name" = 'Hodor' AND "Last Name" IS NULL
            GO

            DELETE FROM "People"
            WHERE "First Name" = 'Daenerys' AND "Last Name" = 'Targaryen'
            GO

            DELETE FROM "People"
            WHERE "First Name" = 'John' AND "Last Name" = 'Snow'
            GO

            DELETE FROM "People"
            WHERE "First Name" = 'Arya' AND "Last Name" = 'Stark'
            GO

            DELETE FROM "People"
            WHERE "First Name" = 'Harry' AND "Last Name" = 'Strickland'
            """);
    }

    /// <inheritdoc />
    public override void DeleteDataOperation_required_args()
    {
        base.DeleteDataOperation_required_args();
        base.AssertSql(
            """
            DELETE FROM "People"
            WHERE "Last Name" = 'Snow'
            """);
    }

    /// <inheritdoc />
    public override void DeleteDataOperation_required_args_composite()
    {
        base.DeleteDataOperation_required_args_composite();
        base.AssertSql(
            """
            DELETE FROM "People"
            WHERE "First Name" = 'John' AND "Last Name" = 'Snow'
            """);
    }

    /// <inheritdoc />
    public override void UpdateDataOperation_all_args()
    {
        base.UpdateDataOperation_all_args();
        base.AssertSql(
            """
            UPDATE "People" SET "Birthplace" = 'Winterfell', "House Allegiance" = 'Stark', "Culture" = 'Northmen'
            WHERE "First Name" = 'Hodor'
            GO

            UPDATE "People" SET "Birthplace" = 'Dragonstone', "House Allegiance" = 'Targaryen', "Culture" = 'Valyrian'
            WHERE "First Name" = 'Daenerys'
            """);
    }

    /// <inheritdoc />
    public override void UpdateDataOperation_all_args_composite()
    {
        base.UpdateDataOperation_all_args_composite();
        base.AssertSql(
            """
            UPDATE "People" SET "House Allegiance" = 'Stark'
            WHERE "First Name" = 'Hodor' AND "Last Name" IS NULL
            GO

            UPDATE "People" SET "House Allegiance" = 'Targaryen'
            WHERE "First Name" = 'Daenerys' AND "Last Name" = 'Targaryen'
            """);
    }

    /// <inheritdoc />
    public override void UpdateDataOperation_all_args_composite_multi()
    {
        base.UpdateDataOperation_all_args_composite_multi();
        base.AssertSql(
            """
            UPDATE "People" SET "Birthplace" = 'Winterfell', "House Allegiance" = 'Stark', "Culture" = 'Northmen'
            WHERE "First Name" = 'Hodor' AND "Last Name" IS NULL
            GO

            UPDATE "People" SET "Birthplace" = 'Dragonstone', "House Allegiance" = 'Targaryen', "Culture" = 'Valyrian'
            WHERE "First Name" = 'Daenerys' AND "Last Name" = 'Targaryen'
            """);
    }

    /// <inheritdoc />
    public override void UpdateDataOperation_all_args_multi()
    {
        base.UpdateDataOperation_all_args_multi();
        base.AssertSql(
            """
            UPDATE "People" SET "Birthplace" = 'Dragonstone', "House Allegiance" = 'Targaryen', "Culture" = 'Valyrian'
            WHERE "First Name" = 'Daenerys'
            """);
    }

    /// <inheritdoc />
    public override void UpdateDataOperation_required_args()
    {
        base.UpdateDataOperation_required_args();
        base.AssertSql(
            """
            UPDATE "People" SET "House Allegiance" = 'Targaryen'
            WHERE "First Name" = 'Daenerys'
            """);
    }

    /// <inheritdoc />
    public override void UpdateDataOperation_required_args_multiple_rows()
    {
        base.UpdateDataOperation_required_args_multiple_rows();
        base.AssertSql(
            """
            UPDATE "People" SET "House Allegiance" = 'Stark'
            WHERE "First Name" = 'Hodor'
            GO

            UPDATE "People" SET "House Allegiance" = 'Targaryen'
            WHERE "First Name" = 'Daenerys'
            """);
    }

    /// <inheritdoc />
    public override void UpdateDataOperation_required_args_composite()
    {
        base.UpdateDataOperation_required_args_composite();
        base.AssertSql(
            """
            UPDATE "People" SET "House Allegiance" = 'Targaryen'
            WHERE "First Name" = 'Daenerys' AND "Last Name" = 'Targaryen'
            """);
    }

    /// <inheritdoc />
    public override void UpdateDataOperation_required_args_composite_multi()
    {
        base.UpdateDataOperation_required_args_composite_multi();
        base.AssertSql(
            """
            UPDATE "People" SET "Birthplace" = 'Dragonstone', "House Allegiance" = 'Targaryen', "Culture" = 'Valyrian'
            WHERE "First Name" = 'Daenerys' AND "Last Name" = 'Targaryen'
            """);
    }

    /// <inheritdoc />
    public override void UpdateDataOperation_required_args_multi()
    {
        base.UpdateDataOperation_required_args_multi();
        base.AssertSql(
            """
            UPDATE "People" SET "Birthplace" = 'Dragonstone', "House Allegiance" = 'Targaryen', "Culture" = 'Valyrian'
            WHERE "First Name" = 'Daenerys'
            """);
    }

    /// <inheritdoc />
    public override void DefaultValue_with_line_breaks(bool isUnicode)
    {
        base.DefaultValue_with_line_breaks(isUnicode);
        this.AssertDefaultLiteral("\r\nVarious Line\rBreaks\n");
    }

    /// <inheritdoc />
    public override void DefaultValue_with_line_breaks_2(bool isUnicode)
    {
        base.DefaultValue_with_line_breaks_2(isUnicode);
        string lines = string.Join("\r\n", Enumerable.Range(0, 300));
        this.AssertDefaultLiteral(lines + "\r\n");
    }

    /// <inheritdoc />
    public override void Sequence_restart_operation(long? startsAt)
    {
        base.Sequence_restart_operation(startsAt);
        Assert.Contains("ALTER SEQUENCE \"dbo\".\"TestRestartSequenceOperation\" SET ", base.Sql);
    }

    private void AssertDefaultLiteral(string value)
    {
        base.AssertSql(
            $"""
            CREATE TABLE "dbo"."TestLineBreaks" (
                "TestDefaultValue" VARCHAR(31995) NOT NULL DEFAULT '{value}'
            )
            """);
    }
}
