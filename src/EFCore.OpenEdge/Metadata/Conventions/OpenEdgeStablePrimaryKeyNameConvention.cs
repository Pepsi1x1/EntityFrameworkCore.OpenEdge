#nullable enable

using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;

namespace EntityFrameworkCore.OpenEdge.Metadata.Conventions;

/// <summary>
/// Names primary keys after stable entity identities so table renames can keep OpenEdge's protected first index.
/// Register in ConfigureConventions when creating a new model. Pin existing constraint names before opting in.
/// </summary>
public sealed class OpenEdgeStablePrimaryKeyNameConvention : IModelFinalizingConvention, IConventionSetPlugin
{
    /// <inheritdoc />
    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        int limit = Math.Min(modelBuilder.Metadata.GetMaxIdentifierLength(), OpenEdgeIdentifier.MAX_LENGTH);
        foreach (IConventionEntityType entity in OpenEdgeTableIdentities.SingleTableEntities(modelBuilder.Metadata))
        {
            if (entity.FindPrimaryKey() is IConventionKey key && key.GetNameConfigurationSource() == null)
            {
                key.Builder.HasName(StableName(entity, limit));
            }
        }
    }

    /// <inheritdoc />
    ConventionSet IConventionSetPlugin.ModifyConventions(ConventionSet conventions)
    {
        conventions.Add(this);
        return conventions;
    }

    private static string StableName(IConventionEntityType entity, int limit)
    {
        string shortName = entity.ShortName();
        string name = $"PK_{shortName}";
        if (entity.Name == shortName && name.Length <= limit && shortName.All(IsIdentifierCharacter))
        {
            return name;
        }

        // Fully qualified types can share a short name. A suffix derived from the complete
        // model name remains stable even if another type is later added or a table name reused.
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(entity.Name));
        string suffix = Convert.ToHexString(digest, 0, 8);
        if (limit <= suffix.Length + 4)
        {
            return ("PK_" + suffix)[..Math.Min(limit, suffix.Length + 3)];
        }

        string prefix = new string(shortName.Where(IsIdentifierCharacter).Take(limit - suffix.Length - 4).ToArray());
        return $"PK_{prefix}_{suffix}";
    }

    private static bool IsIdentifierCharacter(char value)
        => char.IsAsciiLetterOrDigit(value) || value == '_';
}
