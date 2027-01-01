using System;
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
}
