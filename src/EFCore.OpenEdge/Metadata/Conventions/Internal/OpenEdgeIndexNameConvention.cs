using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal;

/// <summary>Bounds physical index identifiers without changing the model's logical index names.</summary>
internal sealed class OpenEdgeIndexNameConvention : IModelFinalizingConvention
{
    /// <inheritdoc />
    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        int limit = modelBuilder.Metadata.GetMaxIdentifierLength();
        IEnumerable<IConventionIndex> indexes = modelBuilder.Metadata.GetEntityTypes()
            .SelectMany(entity => entity.GetDeclaredIndexes());
        foreach (IGrouping<StoreObjectIdentifier?, IConventionIndex> group in indexes
            .GroupBy(index => StoreObjectIdentifier.Create(index.DeclaringEntityType, StoreObjectType.Table)))
        {
            if (group.Key is not StoreObjectIdentifier table)
            {
                continue;
            }

            // HasIndex(..., name) sets the model name. EF also uses that name in SQL
            // unless HasDatabaseName explicitly overrides the physical identifier.
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<(IConventionIndex Index, string Name)> pending = [];
            foreach (IConventionIndex index in group)
            {
                string name = index.GetDatabaseName(table);
                if (name == null)
                {
                    continue;
                }

                if (name.Length > limit && index.GetDatabaseNameConfigurationSource() == null)
                {
                    pending.Add((index, name));
                }
                else
                {
                    names.Add(name);
                }
            }

            foreach ((IConventionIndex index, string name) in pending)
            {
                index.Builder.HasDatabaseName(OpenEdgeIdentifier.ReserveName(name, names, limit));
            }
        }
    }
}
