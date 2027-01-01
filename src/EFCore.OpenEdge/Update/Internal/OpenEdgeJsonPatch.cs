#nullable enable

using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace EntityFrameworkCore.OpenEdge.Update.Internal
{
    /// <summary>Replaces one EF JSON path without losing other values in the persisted CLOB.</summary>
    internal static class OpenEdgeJsonPatch
    {
        internal static string Apply(string document, StructuredJsonPath path, string? jsonFragment)
        {
            ArgumentNullException.ThrowIfNull(document);
            ArgumentNullException.ThrowIfNull(path);

            // A repeated property makes a path ambiguous. Never silently update only one occurrence.
            JsonDocumentOptions options = new JsonDocumentOptions { AllowDuplicateProperties = false };
            JsonNode? replacement = jsonFragment == null ? null : JsonNode.Parse(jsonFragment, documentOptions: options);
            if (path.IsRoot)
            {
                return replacement?.ToJsonString() ?? "null";
            }

            JsonNode? root = JsonNode.Parse(document, documentOptions: options);
            JsonNode? current = root;
            int ordinal = 0;
            for (int i = 0; i < path.Segments.Count; i++)
            {
                StructuredJsonPathSegment segment = path.Segments[i];
                bool last = i == path.Segments.Count - 1;
                if (segment.IsArray)
                {
                    // EF stores indices separately, with one entry per array segment only.
                    if (path.Indices?[ordinal++] is not int index)
                    {
                        throw new InvalidOperationException($"OpenEdge JSON updates require an explicit index in '{path}'.");
                    }

                    if (current is not JsonArray array || index < 0 || index >= array.Count)
                    {
                        throw new InvalidOperationException($"OpenEdge JSON path '{path}' has no array element at index {index}.");
                    }

                    if (last)
                    {
                        array[index] = replacement;
                        break;
                    }

                    current = array[index];
                }
                else
                {
                    if (current is not JsonObject obj || segment.PropertyName is not string name)
                    {
                        throw new InvalidOperationException($"OpenEdge JSON path '{path}' requires an object at segment {i}.");
                    }

                    if (last)
                    {
                        // A null assignment stores JSON null. Removing the property would lose that distinction.
                        obj[name] = replacement;
                        break;
                    }

                    current = obj[name];
                }
            }

            return root?.ToJsonString() ?? "null";
        }
    }
}
