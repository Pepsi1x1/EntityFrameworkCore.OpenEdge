using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Storage;
using NetTopologySuite.Geometries;

namespace EntityFrameworkCore.OpenEdge.NetTopologySuite.Storage;

internal sealed class OpenEdgeGeometryMappingPlugin : IRelationalTypeMappingSourcePlugin
{
    private const int MAX_VARBINARY_LENGTH = 31995;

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
            throw new NotSupportedException("OpenEdge does not support geometry keys or indexes.");
        }

        RelationalTypeMapping mapping = GetMapping(type);
        string? storeType = mappingInfo.StoreTypeNameBase;
        if (string.Equals(storeType, "varbinary", StringComparison.OrdinalIgnoreCase)
            || string.Equals(storeType, "binary varying", StringComparison.OrdinalIgnoreCase)
            || (storeType == null && mappingInfo.Size is > 0 and <= MAX_VARBINARY_LENGTH))
        {
            if (mappingInfo.Size is not int size || size is < 1 or > MAX_VARBINARY_LENGTH)
            {
                throw new NotSupportedException($"OpenEdge VARBINARY geometry columns require a width of 1 to {MAX_VARBINARY_LENGTH} bytes.");
            }

            RelationalTypeMapping bounded = mapping.WithStoreTypeAndSize("varbinary", size);
            return bounded.Clone(mappingInfo, storeTypePostfix: StoreTypePostfix.Size);
        }

        if (storeType != null && !string.Equals(storeType, "blob", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException($"OpenEdge stores geometries in BLOB or VARBINARY columns. Unsupported column type '{storeType}'.");
        }

        return mapping;
    }

    internal static RelationalTypeMapping GetMapping(Type type)
        => Mappings.TryGetValue(type, out RelationalTypeMapping? mapping)
            ? mapping
            : throw new NotSupportedException($"OpenEdge cannot round-trip geometry type '{type.Name}' in EWKB.");
}
