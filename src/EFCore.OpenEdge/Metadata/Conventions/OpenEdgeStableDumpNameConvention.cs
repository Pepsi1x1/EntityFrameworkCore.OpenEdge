#nullable enable

using System;
using System.Collections.Generic;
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
/// Assigns a database-wide dump file name when creating a table. Register in ConfigureConventions
/// for new models whose tables may be renamed. Existing dump file names are never changed.
/// </summary>
public sealed class OpenEdgeStableDumpNameConvention : IModelFinalizingConvention, IConventionSetPlugin
{
    internal const string DUMP_NAME = "OpenEdge:DumpName";

    /// <inheritdoc />
    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (IConventionEntityType entity in OpenEdgeTableIdentities.SingleTableEntities(modelBuilder.Metadata))
        {
            string name = entity[DUMP_NAME] is object configured ? Validate(configured) : GenerateName(entity);
            if (!names.Add(name))
            {
                throw new InvalidOperationException($"The OpenEdge dump name '{name}' is already assigned to another table.");
            }

            entity.Builder.HasAnnotation(DUMP_NAME, name);
        }
    }

    /// <inheritdoc />
    ConventionSet IConventionSetPlugin.ModifyConventions(ConventionSet conventions)
    {
        conventions.Add(this);
        return conventions;
    }

    internal static string Validate(object value)
    {
        if (value is not string { Length: > 0 and <= 32 } name || !char.IsAsciiLetter(name[0])
            || !name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'))
        {
            throw new InvalidOperationException(
                "OpenEdge dump names must start with an ASCII letter and contain up to 32 ASCII letters, digits or underscores.");
        }

        return name;
    }

    private static string GenerateName(IConventionEntityType entity)
    {
        // OpenEdge retains the old dump name on RENAME TO. Include the schema and the full
        // entity identity, so reusing the old table name for another entity remains possible.
        string owner = (entity.GetSchema() ?? string.Empty).ToUpperInvariant();
        string identity = FormattableString.Invariant($"{owner.Length}:{owner}{entity.Name}");
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
        return "EF" + Convert.ToHexString(digest, 0, 15);
    }
}
