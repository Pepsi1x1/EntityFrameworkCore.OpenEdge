#nullable enable

using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal;

/// <summary>Finds table mappings with a single model identity that survives a physical rename.</summary>
internal static class OpenEdgeTableIdentities
{
    internal static IEnumerable<IConventionEntityType> SingleTableEntities(IConventionModel model)
    {
        foreach (IGrouping<StoreObjectIdentifier?, IConventionEntityType> table in model.GetEntityTypes()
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
            if (entity.BaseType == null && !entity.GetDerivedTypes().Any() && !entity.IsOwned()
                && !entity.GetMappingFragments(StoreObjectType.Table).Any())
            {
                yield return entity;
            }
        }
    }
}
