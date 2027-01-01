#nullable enable

using System;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping
{
    /// <summary>Validates predicates that would compare large objects on the server.</summary>
    internal static class OpenEdgeLargeObject
    {
        internal static void EnsureComparable(RelationalTypeMapping? mapping)
        {
            // OpenEdge 12.8 can terminate its SQL worker when binding a comparison
            // against a LOB. Null tests do not bind values and remain supported.
            string? type = mapping?.StoreTypeNameBase;
            if (string.Equals(type, "blob", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "clob", StringComparison.OrdinalIgnoreCase))
            {
                throw new NotSupportedException(
                    $"OpenEdge cannot compare {type} values. Use a bounded VARBINARY or VARCHAR column for comparisons.");
            }
        }
    }
}
