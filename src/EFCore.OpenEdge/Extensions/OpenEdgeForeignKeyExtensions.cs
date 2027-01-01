#nullable enable

using System;
using System.Linq;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Microsoft.EntityFrameworkCore;

/// <summary>Configures OpenEdge actions on individual relationships.</summary>
public static class OpenEdgeForeignKeyExtensions
{
    private const string SAVE_CHANGES_ACTION = "OpenEdge:SaveChangesAction";

    // Owned rows and TPT base/derived rows form a single entity graph. EF tracks
    // the rows together and orders their deletes without a database cascade.
    internal static bool RequiresCascadeMetadata(this IReadOnlyForeignKey foreignKey)
        => foreignKey.IsOwnership
            || foreignKey.IsBaseLinking()
                && foreignKey.DeclaringEntityType.GetMappingStrategy() == RelationalAnnotationNames.TptMappingStrategy
                && foreignKey.DeclaringEntityType.GetAllBaseTypes().Contains(foreignKey.PrincipalEntityType);

    /// <summary>
    /// Applies a cascade delete or sets nullable foreign keys to null for dependents
    /// outside the change tracker. The provider runs these statements in the same
    /// transaction as the tracked principal delete. The database foreign key remains
    /// restrictive for direct SQL, bulk deletes and other writers.
    /// </summary>
    /// <param name="foreignKey">A relationship between separate tables.</param>
    /// <param name="action">Either <see cref="DeleteBehavior.Cascade"/> or <see cref="DeleteBehavior.SetNull"/>.</param>
    /// <returns>The configured foreign key.</returns>
    public static IMutableForeignKey UseOpenEdgeSaveChangesCascade(this IMutableForeignKey foreignKey, DeleteBehavior action)
    {
        ArgumentNullException.ThrowIfNull(foreignKey);
        ValidateRelationship(foreignKey, action);
        foreignKey.DeleteBehavior = ClientBehavior(action);
        foreignKey[SAVE_CHANGES_ACTION] = action;
        return foreignKey;
    }

    internal static DeleteBehavior? GetOpenEdgeSaveChangesAction(this IReadOnlyForeignKey foreignKey)
    {
        if (foreignKey[SAVE_CHANGES_ACTION] is not DeleteBehavior action)
        {
            return null;
        }

        // Later fluent configuration can change requiredness after the original opt-in.
        ValidateRelationship(foreignKey, action);
        if (foreignKey.DeleteBehavior != ClientBehavior(action))
        {
            throw new InvalidOperationException("The relationship delete behavior conflicts with its OpenEdge SaveChanges action.");
        }

        return action;
    }

    private static void ValidateRelationship(IReadOnlyForeignKey foreignKey, DeleteBehavior action)
    {
        if (foreignKey.IsOwnership || foreignKey.DeclaringEntityType == foreignKey.PrincipalEntityType)
        {
            throw new NotSupportedException("OpenEdge SaveChanges cascades require a non-owned, non-recursive relationship.");
        }

        // An optional composite relationship may still contain a required column.
        if (action == DeleteBehavior.SetNull && (foreignKey.IsRequired || foreignKey.Properties.Any(property => !property.IsNullable)))
        {
            throw new InvalidOperationException("OpenEdge SET NULL requires an optional relationship with all foreign key columns nullable.");
        }
    }

    private static DeleteBehavior ClientBehavior(DeleteBehavior action)
        => action switch
        {
            DeleteBehavior.Cascade => DeleteBehavior.ClientCascade,
            DeleteBehavior.SetNull => DeleteBehavior.ClientSetNull,
            _ => throw new ArgumentOutOfRangeException(nameof(action), "Specify Cascade or SetNull.")
        };
}
