using System;
using System.Linq;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal;

/// <summary>Uses indexable character storage for indexed JSON containers.</summary>
internal sealed class OpenEdgeJsonIndexConvention : IModelFinalizingConvention
{
    /// <inheritdoc />
    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
    {
        // EF resolves structural JSON mappings without passing IsKeyOrIndex. A CLOB
        // cannot back an OpenEdge index, so use the same default width as indexed text.
        foreach (IConventionIndex index in modelBuilder.Metadata.GetEntityTypes().SelectMany(entity => entity.GetDeclaredIndexes()))
        {
            foreach (IConventionPropertyBase property in index.Properties)
            {
                IConventionTypeBase type = property is IConventionComplexProperty complex ? complex.ComplexType : property.DeclaringType;
                if (type is not IConventionComplexType document || !document.IsMappedToJson())
                {
                    continue;
                }

                while (document.ComplexProperty.DeclaringType is IConventionComplexType parent && parent.IsMappedToJson())
                {
                    document = parent;
                }

                // EF's relational index targets the containing column for paths too.
                // A unique index on that column cannot enforce a member's uniqueness.
                if (index.IsUnique && document.ComplexProperty != property)
                {
                    throw new InvalidOperationException("OpenEdge cannot enforce a unique index on a member inside a JSON document.");
                }

                if (document.GetContainerColumnType() == null)
                {
                    document.SetContainerColumnType($"varchar({OpenEdgeTypeMappingSource.DEFAULT_INDEX_SIZE})");
                }
            }
        }
    }
}
