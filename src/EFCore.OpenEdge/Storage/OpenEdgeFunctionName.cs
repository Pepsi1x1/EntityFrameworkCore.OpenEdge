using System;
using EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal;

namespace EntityFrameworkCore.OpenEdge.Storage;

/// <summary>Quotes the database owner for provider-supplied SQL functions.</summary>
internal static class OpenEdgeFunctionName
{
    internal static void ValidateSchema(string schema)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        if (schema.Length > OpenEdgeIdentifier.MAX_LENGTH || schema.Contains('\0'))
        {
            throw new ArgumentException("The OpenEdge schema name is too long or contains a null character.", nameof(schema));
        }
    }

    internal static string Qualify(string schema, string name)
    {
        ValidateSchema(schema);
        string owner = schema.Replace("\"", "\"\"", StringComparison.Ordinal);
        return $"\"{owner}\".\"{name}\"";
    }
}
