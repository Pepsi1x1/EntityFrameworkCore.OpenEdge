using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal
{
    /// <summary>Separates implicit join tables that collide with existing names after truncation.</summary>
    internal sealed class OpenEdgeJoinTableConvention : IModelFinalizingConvention
    {
        /// <inheritdoc />
        public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
        {
            IConventionModel model = modelBuilder.Metadata;
            int limit = model.GetMaxIdentifierLength();
            foreach (IGrouping<string, IConventionEntityType> schema in model.GetEntityTypes().GroupBy(type => type.GetSchema()))
            {
                HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (IConventionEntityType type in schema.OrderBy(IsImplicitJoin))
                {
                    string name = type.GetTableName();
                    if (name == null)
                    {
                        continue;
                    }

                    // A principal name may already occupy all available characters. Shorten
                    // only the implicit join, preserving explicit names and table splitting.
                    if (!names.Add(name) && name.Length == limit && IsImplicitJoin(type))
                    {
                        name = OpenEdgeIdentifier.ReserveName(name, names, limit);
                        type.Builder.ToTable(name);
                    }

                    UniquifyColumns(type, StoreObjectIdentifier.Table(name, schema.Key), limit);
                }
            }
        }

        private static void UniquifyColumns(IConventionEntityType type, StoreObjectIdentifier table, int limit)
        {
            // A composite key can have several properties whose prefixes consume the entire identifier.
            // Reserve explicit names first and never change explicitly mapped columns.
            HashSet<string> columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (IConventionProperty property in type.GetDeclaredProperties()
                .OrderBy(property => property.GetColumnNameConfigurationSource() == null))
            {
                string name = property.GetColumnName(table);
                if (name != null && !columns.Add(name) && name.Length == limit
                    && property.GetColumnNameConfigurationSource() == null)
                {
                    property.Builder.HasColumnName(OpenEdgeIdentifier.ReserveName(name, columns, limit));
                }
            }
        }

        private static bool IsImplicitJoin(IConventionEntityType entity)
            => entity.HasSharedClrType
                && entity.GetTableNameConfigurationSource() == null
                && entity.GetDeclaredForeignKeys().Any(key => key.GetReferencingSkipNavigations().Any());
    }
}
