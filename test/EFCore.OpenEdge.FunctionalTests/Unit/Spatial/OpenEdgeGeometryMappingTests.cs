using System;
using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.IO;
using System.Linq.Expressions;
using System.Reflection;
using EntityFrameworkCore.OpenEdge.Extensions;
using EntityFrameworkCore.OpenEdge.NetTopologySuite;
using EntityFrameworkCore.OpenEdge.NetTopologySuite.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.Extensions.DependencyInjection;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Spatial;

/// <summary>Exercises geometry type mappings through public EF services without opening a database.</summary>
public sealed class OpenEdgeGeometryMappingTests
{
    /// <summary>Checks the actual ODBC parameter and the expression used to materialize its bytes.</summary>
    [Fact]
    public void BinaryParameterAndReaderPreserveSridAndAllOrdinates()
    {
        using DbContext context = CreateContext();
        IRelationalTypeMappingSource mappings = context.GetService<IRelationalTypeMappingSource>();
        RelationalTypeMapping mapping = mappings.GetMapping(typeof(Point));
        GeometryFactory factory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);
        CoordinateZM coordinate = new CoordinateZM(1, 2, 3, 4);
        Point point = factory.CreatePoint(coordinate);
        using OdbcCommand command = new OdbcCommand();

        DbParameter parameter = mapping.CreateParameter(command, "point", point);
        byte[] bytes = Assert.IsType<byte[]>(parameter.Value);
        Assert.Equal(DbType.Binary, parameter.DbType);
        Assert.Equal("blob(1073741823)", mapping.StoreType);
        string expectedHex = Convert.ToHexString(bytes);
        string sql = mapping.GenerateSqlLiteral(point);
        Assert.Equal($"x'{expectedHex}'", sql);

        Point materialized = MaterializePoint(mapping, bytes);
        AssertPoint(point, materialized);

        Expression literal = mapping.GenerateCodeLiteral(point);
        Func<Point> createPoint = Expression.Lambda<Func<Point>>(literal).Compile();
        Point generated = createPoint();
        AssertPoint(point, generated);
    }

    /// <summary>A null geometry parameter still needs a binary ODBC binding.</summary>
    [Fact]
    public void NullParameterHasBinaryType()
    {
        using DbContext context = CreateContext();
        IRelationalTypeMappingSource mappings = context.GetService<IRelationalTypeMappingSource>();
        RelationalTypeMapping mapping = mappings.GetMapping(typeof(Geometry));
        using OdbcCommand command = new OdbcCommand();

        DbParameter parameter = mapping.CreateParameter(command, "geometry", null, nullable: true);

        Assert.Equal(DbType.Binary, parameter.DbType);
        Assert.True(parameter.IsNullable);
        Assert.Same(DBNull.Value, parameter.Value);
    }

    /// <summary>VARBINARY uses the same EWKB format and enforces its width before calling the driver.</summary>
    [Fact]
    public void BoundedGeometryChecksParametersAndLiterals()
    {
        using DbContext context = CreateContext();
        IRelationalTypeMappingSource mappings = context.GetService<IRelationalTypeMappingSource>();
        RelationalTypeMapping bounded = mappings.FindMapping(typeof(Point), "varbinary(256)");
        RelationalTypeMapping narrow = mappings.FindMapping(typeof(Point), "varbinary(8)");
        using OdbcCommand command = new OdbcCommand();
        Point point = new Point(1, 2, 3);

        DbParameter parameter = bounded.CreateParameter(command, "point", point);

        Assert.Equal("varbinary(256)", bounded.StoreType);
        Assert.Equal(256, bounded.Size);
        Assert.Equal(DbType.Binary, parameter.DbType);
        byte[] bytes = Assert.IsType<byte[]>(parameter.Value);
        Point restored = MaterializePoint(bounded, bytes);
        AssertPoint(point, restored);
        Assert.Throws<InvalidOperationException>(() => narrow.CreateParameter(command, "point", point));
        Assert.Throws<InvalidOperationException>(() => narrow.GenerateSqlLiteral(point));
        Assert.Throws<NotSupportedException>(() => mappings.FindMapping(typeof(Point), "varbinary(31996)"));
    }

    /// <summary>Ensures M-only coordinates stay distinct from Z-only coordinates in storage.</summary>
    [Fact]
    public void CollectionMembersRetainDifferentOrdinates()
    {
        GeometryFactory factory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: 3857);
        CoordinateZ elevation = new CoordinateZ(10, 20, 30);
        CoordinateM measure = new CoordinateM(11, 21, 31);
        Point elevated = factory.CreatePoint(elevation);
        Point measured = factory.CreatePoint(measure);
        GeometryCollection collection = factory.CreateGeometryCollection([elevated, measured]);

        byte[] bytes = OpenEdgeGeometryBinary.Write(collection);
        GeometryCollection result = OpenEdgeGeometryBinary.Read<GeometryCollection>(bytes);

        Assert.Equal(collection.SRID, result.SRID);
        AssertPoint(elevated, (Point)result[0]);
        AssertPoint(measured, (Point)result[1]);
        Assert.Throws<InvalidDataException>(() => OpenEdgeGeometryBinary.Read<Point>(bytes));
    }

    /// <summary>Negative SRIDs would silently lose their value in NTS's EWKB reader.</summary>
    [Fact]
    public void NegativeSpatialReferenceIdIsRejected()
    {
        GeometryFactory factory = NtsGeometryServices.Instance.CreateGeometryFactory(srid: -1);
        Coordinate coordinate = new Coordinate(1, 2);
        Point point = factory.CreatePoint(coordinate);

        Assert.Throws<NotSupportedException>(() => OpenEdgeGeometryBinary.Write(point));
    }

    /// <summary>Checks the default EF WKT JSON representation.</summary>
    [Fact]
    public void GeometryJsonUsesWkt()
    {
        using DbContext context = CreateContext();
        IRelationalTypeMappingSource mappings = context.GetService<IRelationalTypeMappingSource>();
        RelationalTypeMapping mapping = mappings.GetMapping(typeof(Point));
        JsonValueReaderWriter writer = mapping.JsonValueReaderWriter;
        Point point = new Point(2, 4);

        string json = writer.ToJsonString(point);
        object result = writer.FromJsonString(json);

        Assert.Equal("\"POINT (2 4)\"", json);
        Point restored = Assert.IsType<Point>(result);
        Assert.Equal(point, restored);
    }

    /// <summary>External service providers can opt in without changing normal byte array mappings.</summary>
    [Fact]
    public void PluginLeavesOrdinaryBlobMappingsIntact()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddEntityFrameworkOpenEdge().AddEntityFrameworkOpenEdgeNetTopologySuite();
        using ServiceProvider provider = services.BuildServiceProvider();
        IRelationalTypeMappingSource mappings = provider.GetRequiredService<IRelationalTypeMappingSource>();

        RelationalTypeMapping polygon = mappings.GetMapping(typeof(Polygon));
        RelationalTypeMapping blob = mappings.GetMapping("blob");

        Assert.Equal(typeof(Polygon), polygon.ClrType);
        Assert.Equal(typeof(byte[]), blob.ClrType);
        Assert.Throws<NotSupportedException>(() => mappings.FindMapping(typeof(LinearRing)));
        Assert.Throws<NotSupportedException>(() => mappings.FindMapping(typeof(Point), "geometry"));
    }

    private static DbContext CreateContext()
    {
        DbContextOptionsBuilder builder = new DbContextOptionsBuilder();
        builder.UseOpenEdge("DSN=GeometryMapping").UseOpenEdgeNetTopologySuite();
        return new DbContext(builder.Options);
    }

    private static Point MaterializePoint(RelationalTypeMapping mapping, byte[] bytes)
    {
        using DataTable table = new DataTable();
        table.Columns.Add("point", typeof(byte[]));
        table.Rows.Add(bytes);
        using DbDataReader reader = table.CreateDataReader();
        Assert.True(reader.Read());
        ParameterExpression source = Expression.Parameter(typeof(DbDataReader), "reader");
        MethodInfo read = mapping.GetDataReaderMethod();
        ConstantExpression ordinal = Expression.Constant(0);
        MethodCallExpression value = Expression.Call(source, read, ordinal);
        Expression materializer = mapping.CustomizeDataReaderExpression(value);
        Func<DbDataReader, Point> readPoint = Expression.Lambda<Func<DbDataReader, Point>>(materializer, source).Compile();
        return readPoint(reader);
    }

    private static void AssertPoint(Point expected, Point actual)
    {
        Assert.Equal(expected.SRID, actual.SRID);
        Assert.Equal(expected.X, actual.X);
        Assert.Equal(expected.Y, actual.Y);
        Assert.Equal(expected.Z, actual.Z);
        Assert.Equal(expected.M, actual.M);
    }
}
