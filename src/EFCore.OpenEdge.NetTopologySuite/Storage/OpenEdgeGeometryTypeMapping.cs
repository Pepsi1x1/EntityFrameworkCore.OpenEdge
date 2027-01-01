using System;
using System.Data;
using System.Data.Common;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace EntityFrameworkCore.OpenEdge.NetTopologySuite.Storage;

internal sealed class OpenEdgeGeometryTypeMapping<TGeometry> : RelationalGeometryTypeMapping<TGeometry, byte[]>
    where TGeometry : Geometry
{
    private static readonly ValueConverter<TGeometry, byte[]> BinaryConverter = new ValueConverter<TGeometry, byte[]>(
        geometry => OpenEdgeGeometryBinary.Write(geometry),
        bytes => OpenEdgeGeometryBinary.Read<TGeometry>(bytes));

    internal OpenEdgeGeometryTypeMapping()
        : base(BinaryConverter, "blob(1073741823)", OpenEdgeGeometryJsonReaderWriter.Instance)
    {
    }

    private OpenEdgeGeometryTypeMapping(RelationalTypeMappingParameters parameters)
        : base(parameters, BinaryConverter)
    {
    }

    public override DbType? DbType => System.Data.DbType.Binary;

    protected override Type WktReaderType => typeof(WKTReader);

    protected override string AsText(object value) => ((Geometry)value).ToText();

    protected override int GetSrid(object value) => ((Geometry)value).SRID;

    protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
        => new OpenEdgeGeometryTypeMapping<TGeometry>(parameters);

    public override MethodInfo GetDataReaderMethod()
        => RelationalTypeMapping.GetDataReaderMethod(typeof(byte[]));

    protected override void ConfigureParameter(DbParameter parameter)
    {
        base.ConfigureParameter(parameter);
        // RelationalGeometryTypeMapping creates parameters itself. Set the binary
        // binding even for DBNull so ODBC never infers character data.
        parameter.DbType = System.Data.DbType.Binary;
        if (parameter.Value is byte[] bytes)
        {
            this.ValidateLength(bytes);
        }
    }

    protected override string GenerateNonNullSqlLiteral(object value)
    {
        byte[] bytes = OpenEdgeGeometryBinary.Write((Geometry)value);
        this.ValidateLength(bytes);
        string hex = Convert.ToHexString(bytes);
        return $"x'{hex}'";
    }

    public override Expression GenerateCodeLiteral(object value)
    {
        // EF's default WKT literal loses the M ordinate.
        byte[] bytes = OpenEdgeGeometryBinary.Write((Geometry)value);
        ConstantExpression binary = Expression.Constant(bytes);
        Type geometryType = value.GetType();
        return Expression.Call(typeof(OpenEdgeGeometryBinary), nameof(OpenEdgeGeometryBinary.Read), [geometryType], binary);
    }

    private void ValidateLength(byte[] bytes)
    {
        if (base.Size is int size && bytes.Length > size)
        {
            throw new InvalidOperationException($"The geometry requires {bytes.Length} EWKB bytes but the column allows {size}.");
        }
    }
}
