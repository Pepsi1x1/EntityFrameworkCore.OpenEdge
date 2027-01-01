using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Storage;
using NetTopologySuite.Geometries;

namespace EntityFrameworkCore.OpenEdge.NetTopologySuite.Storage;

internal sealed class OpenEdgeGeometryMappingPlugin : IRelationalTypeMappingSourcePlugin
{
    private static readonly Dictionary<Type, RelationalTypeMapping> Mappings = new Dictionary<Type, RelationalTypeMapping>
    {
        [typeof(Geometry)] = new OpenEdgeGeometryTypeMapping<Geometry>(),
        [typeof(Point)] = new OpenEdgeGeometryTypeMapping<Point>(),
        [typeof(LineString)] = new OpenEdgeGeometryTypeMapping<LineString>(),
        [typeof(Polygon)] = new OpenEdgeGeometryTypeMapping<Polygon>(),
        [typeof(MultiPoint)] = new OpenEdgeGeometryTypeMapping<MultiPoint>(),
        [typeof(MultiLineString)] = new OpenEdgeGeometryTypeMapping<MultiLineString>(),
        [typeof(MultiPolygon)] = new OpenEdgeGeometryTypeMapping<MultiPolygon>(),
        [typeof(GeometryCollection)] = new OpenEdgeGeometryTypeMapping<GeometryCollection>()
    };

    public RelationalTypeMapping? FindMapping(in RelationalTypeMappingInfo mappingInfo)
    {
        Type? type = mappingInfo.ClrType;
        if (type == null || !typeof(Geometry).IsAssignableFrom(type))
        {
            return null;
        }

        if (mappingInfo.IsKeyOrIndex)
        {
            throw new NotSupportedException("OpenEdge cannot use a geometry BLOB as a key or index column.");
        }

        string? storeType = mappingInfo.StoreTypeNameBase;
        if (storeType != null && !string.Equals(storeType, "blob", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException($"OpenEdge stores geometries in BLOB columns. Unsupported column type '{storeType}'.");
        }

        return GetMapping(type);
    }

    internal static RelationalTypeMapping GetMapping(Type type)
        => Mappings.TryGetValue(type, out RelationalTypeMapping? mapping)
            ? mapping
            : throw new NotSupportedException($"OpenEdge cannot round-trip geometry type '{type.Name}' in EWKB.");
}
