using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal
{
    /// <summary>Disambiguates truncated constraint names on relationships within one table.</summary>
    internal sealed class OpenEdgeForeignKeyNameConvention : IModelFinalizingConvention
    {
        /// <inheritdoc />
        public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
        {
            // EF's shared-table convention skips relationships pointing back to the same table.
            int limit = modelBuilder.Metadata.GetMaxIdentifierLength();
            IEnumerable<IConventionForeignKey> foreignKeys = modelBuilder.Metadata.GetEntityTypes()
                .SelectMany(entity => entity.GetDeclaredForeignKeys());
            foreach (IGrouping<StoreObjectIdentifier?, IConventionForeignKey> group in foreignKeys
                .GroupBy(key => StoreObjectIdentifier.Create(key.DeclaringEntityType, StoreObjectType.Table)))
            {
                if (group.Key is not StoreObjectIdentifier table)
                {
                    continue;
                }

                HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<(IConventionForeignKey Key, string Name)> selfReferences = [];
                foreach (IConventionForeignKey key in group)
                {
                    StoreObjectIdentifier? principal = StoreObjectIdentifier.Create(key.PrincipalEntityType, StoreObjectType.Table);
                    if (!principal.HasValue)
                    {
                        continue;
                    }

                    string name = key.GetConstraintName(table, principal.Value);
                    if (name == null)
                    {
                        continue;
                    }

                    if (table == principal.Value && key.GetConstraintNameConfigurationSource() == null)
                    {
                        selfReferences.Add((key, name));
                    }
                    else
                    {
                        names.Add(name);
                    }
                }

                foreach ((IConventionForeignKey key, string name) in selfReferences)
                {
                    if (!names.Add(name))
                    {
                        string unique = OpenEdgeIdentifier.ReserveName(name, names, limit);
                        key.Builder.HasConstraintName(unique);
                    }
                }
            }
        }

    }
}
