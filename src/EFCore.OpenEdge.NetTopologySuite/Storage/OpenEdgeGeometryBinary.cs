using System;
using System.IO;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace EntityFrameworkCore.OpenEdge.NetTopologySuite.Storage;

/// <summary>Converts geometry values to and from OpenEdge BLOBs, including in generated query code.</summary>
public static class OpenEdgeGeometryBinary
{
    /// <summary>Writes extended well-known binary with SRID and the geometry's coordinate ordinates.</summary>
    public static byte[] Write(Geometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        Ordinates ordinates = GetOrdinates(geometry);
        bool emitZ = (ordinates & Ordinates.Z) != 0;
        bool emitM = (ordinates & Ordinates.M) != 0;
        WKBWriter writer = new WKBWriter(ByteOrder.LittleEndian, handleSRID: true, emitZ, emitM);
        return writer.Write(geometry);
    }

    /// <summary>Reads an EWKB column and checks its geometry type against the mapped property.</summary>
    public static TGeometry Read<TGeometry>(byte[] bytes)
        where TGeometry : Geometry
    {
        ArgumentNullException.ThrowIfNull(bytes);
        WKBReader reader = new WKBReader { IsStrict = true };
        Geometry geometry = reader.Read(bytes);
        if (geometry is not TGeometry value)
        {
            throw new InvalidDataException($"Expected a {typeof(TGeometry).Name} column value but found {geometry.GeometryType}.");
        }

        return value;
    }

    private static Ordinates GetOrdinates(Geometry geometry)
    {
        // NTS treats a negative SRID as absent when reading extended WKB.
        if (geometry.SRID < 0)
        {
            throw new NotSupportedException("EWKB storage requires a nonnegative spatial reference ID.");
        }

        // A standalone LinearRing would otherwise silently come back as a LineString.
        Type type = geometry.GetType();
        OpenEdgeGeometryMappingPlugin.GetMapping(type);
        switch (geometry)
        {
            case Point point:
                return point.CoordinateSequence.Ordinates;
            case LineString line:
                return line.CoordinateSequence.Ordinates;
            case Polygon polygon:
                Ordinates rings = polygon.ExteriorRing.CoordinateSequence.Ordinates;
                for (int index = 0; index < polygon.NumInteriorRings; index++)
                {
                    rings |= polygon.GetInteriorRingN(index).CoordinateSequence.Ordinates;
                }

                return rings;
            case GeometryCollection collection:
                Ordinates members = Ordinates.XY;
                for (int index = 0; index < collection.NumGeometries; index++)
                {
                    Geometry member = collection.GetGeometryN(index);
                    members |= GetOrdinates(member);
                }

                return members;
            default:
                throw new NotSupportedException($"Unsupported geometry type '{type.Name}'.");
        }
    }
}
