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
        foreach (IGrouping<StoreObjectIdentifier?, IConventionEntityType> table in modelBuilder.Metadata.GetEntityTypes()
            .Where(entity => !entity.IsMappedToJson())
            .GroupBy(entity => StoreObjectIdentifier.Create(entity, StoreObjectType.Table)))
        {
            // A shared table has several possible naming roots. Conversely a single TPT, TPC
            // or split entity key may correspond to constraints on more than one table.
            if (table.Key == null || table.Skip(1).Any())
            {
                continue;
            }

            IConventionEntityType entity = table.Single();
            if (entity.BaseType != null || entity.GetDerivedTypes().Any() || entity.IsOwned()
                || entity.GetMappingFragments(StoreObjectType.Table).Any()
                || entity.FindPrimaryKey() is not IConventionKey key || key.GetNameConfigurationSource() != null)
            {
                continue;
            }

            key.Builder.HasName(StableName(entity, limit));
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
