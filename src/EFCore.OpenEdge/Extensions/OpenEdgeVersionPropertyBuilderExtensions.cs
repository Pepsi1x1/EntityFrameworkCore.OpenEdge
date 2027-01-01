#nullable enable

using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Microsoft.EntityFrameworkCore;

/// <summary>Configures optimistic concurrency for OpenEdge tracked writes.</summary>
public static class OpenEdgeVersionPropertyBuilderExtensions
{
    private const string SAVE_CHANGES_VERSION = "OpenEdge:SaveChangesVersion";
    internal const int VERSION_SIZE = 16;

    /// <summary>
    /// Assigns a fresh 16-byte token on every tracked insert or update, checks the
    /// original token on updates and deletes, and reads the stored token back.
    /// Bulk operations, direct SQL and other writers must update the token themselves.
    /// </summary>
    /// <param name="builder">A binary property on a table with an application-supplied key.</param>
    /// <returns>The property builder for further configuration.</returns>
    public static PropertyBuilder<byte[]> UseOpenEdgeSaveChangesVersion(this PropertyBuilder<byte[]> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.IsRequired().IsRowVersion().HasMaxLength(VERSION_SIZE).HasAnnotation(SAVE_CHANGES_VERSION, true);
    }

    internal static bool IsOpenEdgeSaveChangesVersion(this IReadOnlyProperty? property)
        => property?[SAVE_CHANGES_VERSION] is true;
}
