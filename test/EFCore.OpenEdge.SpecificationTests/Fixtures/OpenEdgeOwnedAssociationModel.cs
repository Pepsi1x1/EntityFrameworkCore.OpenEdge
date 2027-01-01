using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Applies the shared OpenEdge table mapping for the owned association models.</summary>
internal static class OpenEdgeOwnedAssociationModel
{
    internal static void MapNestedCollection(ModelBuilder modelBuilder)
    {
        // Both upstream fixtures explicitly map this table beyond OpenEdge's 32-character limit.
        foreach (IMutableEntityType entity in modelBuilder.Model.GetEntityTypes())
        {
            if (entity.GetTableName() == "RelatedCollection_NestedCollection")
            {
                entity.SetTableName("RelatedCollection_Nested");
            }
        }
    }
}
