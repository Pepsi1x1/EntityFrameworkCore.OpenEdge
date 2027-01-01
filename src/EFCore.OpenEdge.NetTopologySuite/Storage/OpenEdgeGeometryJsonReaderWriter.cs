using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.Json;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace EntityFrameworkCore.OpenEdge.NetTopologySuite.Storage;

/// <summary>Reads and writes the WKT string format used by EF geometry JSON properties.</summary>
public sealed class OpenEdgeGeometryJsonReaderWriter : JsonValueReaderWriter<Geometry>
{
    /// <summary>Gets the stateless JSON reader and writer used by geometry mappings.</summary>
    public static OpenEdgeGeometryJsonReaderWriter Instance { get; } = new OpenEdgeGeometryJsonReaderWriter();

    private OpenEdgeGeometryJsonReaderWriter()
    {
    }

    /// <inheritdoc />
    public override Expression ConstructorExpression
        => Expression.Property(null, typeof(OpenEdgeGeometryJsonReaderWriter), nameof(Instance));

    /// <inheritdoc />
    public override Geometry FromJsonTyped(ref Utf8JsonReaderManager manager, object? existingObject = null)
    {
        string text = manager.CurrentReader.GetString() ?? throw new JsonException("Expected a WKT string.");
        WKTReader reader = new WKTReader();
        return reader.Read(text);
    }

    /// <inheritdoc />
    public override void ToJsonTyped(Utf8JsonWriter writer, Geometry value)
    {
        string text = value.ToText();
        writer.WriteStringValue(text);
    }
}
