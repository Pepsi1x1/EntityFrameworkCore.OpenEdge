using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal
{
    /// <summary>Uses client-side cascades for required foreign keys across separate rows.</summary>
    internal sealed class OpenEdgeDeleteConvention : IModelFinalizingConvention
    {
        /// <inheritdoc />
        public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
        {
            // Requiredness and row sharing can both change while the user configures keys and tables.
            // Wait for the final mapping so table-splitting links retain EF's cascade semantics.
            IEnumerable<IConventionForeignKey> foreignKeys = modelBuilder.Metadata.GetEntityTypes()
                .SelectMany(entity => entity.GetDeclaredForeignKeys());
            foreach (IConventionForeignKey foreignKey in foreignKeys)
            {
                if (foreignKey.RequiresCascadeMetadata() || foreignKey.DeleteBehavior != DeleteBehavior.Cascade
                    || foreignKey.GetDeleteBehaviorConfigurationSource() != ConfigurationSource.Convention)
                {
                    continue;
                }

                StoreObjectIdentifier? table = StoreObjectIdentifier.Create(foreignKey.DeclaringEntityType, StoreObjectType.Table);
                if (table.HasValue && !foreignKey.IsRowInternal(table.Value))
                {
                    foreignKey.Builder.OnDelete(DeleteBehavior.ClientCascade);
                }
            }
        }
    }
}
