#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping
{
    /// <summary>Validates predicates that would compare large objects on the server.</summary>
    internal static class OpenEdgeLargeObject
    {
        internal static bool IsLargeObject([NotNullWhen(true)] RelationalTypeMapping? mapping)
            => string.Equals(mapping?.StoreTypeNameBase, "blob", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mapping?.StoreTypeNameBase, "clob", StringComparison.OrdinalIgnoreCase);

        internal static void EnsureComparable(RelationalTypeMapping? mapping)
        {
            // OpenEdge 12.8 can terminate its SQL worker when binding a comparison
            // against a LOB. Null tests do not bind values and remain supported.
            if (IsLargeObject(mapping))
            {
                throw new NotSupportedException(
                    $"OpenEdge cannot compare {mapping.StoreTypeNameBase} values. Use a bounded VARBINARY or VARCHAR column for comparisons.");
            }
        }
    }
}
