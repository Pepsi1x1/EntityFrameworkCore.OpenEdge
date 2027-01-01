using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities;

/// <summary>Configures the provider's sequence generation for models that assume numeric identities.</summary>
internal sealed class OpenEdgeTestKeyConvention : IConventionSetPlugin, IModelFinalizingConvention
{
    /// <inheritdoc />
    public ConventionSet ModifyConventions(ConventionSet conventionSet)
    {
        conventionSet.ModelFinalizingConventions.Add(this);
        return conventionSet;
    }

    /// <inheritdoc />
    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        IConventionModel model = modelBuilder.Metadata;
        string? owner = model.GetDefaultSchema();
        if (owner == null || !owner.StartsWith("EFSPEC_", StringComparison.Ordinal))
        {
            return;
        }

        Dictionary<string, string> sequences = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (IConventionProperty key in model.GetEntityTypes().SelectMany(type => type.GetDeclaredProperties()))
        {
            // Derived TPT rows and split table fragments reuse the root's generated key.
            // An actual dependent still takes its value from the principal.
            if (key.ValueGenerated != ValueGenerated.OnAdd || !key.IsPrimaryKey()
                || key.GetContainingForeignKeys().Any(foreignKey =>
                    foreignKey.DeclaringEntityType == key.DeclaringType && !IsSplitTableLink(foreignKey))
                || key.GetValueGeneratorFactory() != null || key.GetDefaultValueSql() != null
                || key.TryGetDefaultValue(out _) || key.GetComputedColumnSql() != null)
            {
                continue;
            }

            // The driver has no identity read-back. Use real, schema-specific OpenEdge sequences
            // and leave explicit keys, converters and server defaults under the fixture's control.
            Type type = key.ClrType;
            if (type != typeof(int) && type != typeof(long) && type != typeof(short))
            {
                continue;
            }

            string? table = key.DeclaringType.GetTableName();
            if (table == null)
            {
                continue;
            }

            // Independent identity counters are significant in the EF seed graphs.
            if (!sequences.TryGetValue(table, out string? sequence))
            {
                sequence = owner + "_" + sequences.Count.ToString(CultureInfo.InvariantCulture);
                sequences.Add(table, sequence);
                model.AddSequence(sequence, "PUB");
            }

            key.Builder.UseOpenEdgeSequence(sequence, "PUB");
        }
    }

    private static bool IsSplitTableLink(IConventionForeignKey foreignKey)
        => foreignKey.PrincipalEntityType == foreignKey.DeclaringEntityType
            && foreignKey.IsUnique
            && foreignKey.IsRequiredDependent
            && foreignKey.PrincipalKey.IsPrimaryKey()
            && foreignKey.Properties.SequenceEqual(foreignKey.PrincipalKey.Properties)
            && foreignKey.DeclaringEntityType.GetMappingFragments(StoreObjectType.Table).Any();
}
