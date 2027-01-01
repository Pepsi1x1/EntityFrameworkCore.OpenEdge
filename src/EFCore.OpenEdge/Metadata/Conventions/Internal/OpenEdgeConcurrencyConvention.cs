using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal
{
    /// <summary>Maps binary concurrency tokens to a type that supports equality in a WHERE clause.</summary>
    internal sealed class OpenEdgeConcurrencyConvention : IModelFinalizingConvention
    {
        /// <inheritdoc />
        public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
        {
            foreach (IConventionEntityType entity in modelBuilder.Metadata.GetEntityTypes())
            {
                foreach (IConventionProperty property in entity.GetDeclaredProperties())
                {
                    if (property.IsConcurrencyToken && property.ClrType == typeof(byte[])
                        && property.GetMaxLength() == null && property.GetColumnTypeConfigurationSource() == null
                        && !property.IsKey() && !property.IsIndex())
                    {
                        // Select comparable storage without giving an unbounded
                        // CLR property an explicit model length.
                        property.Builder.HasColumnType($"varbinary({OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE})");
                    }
                }
            }
        }
    }
}
