using System.Linq;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Preserves the store actions requested by EF's graph models.</summary>
internal static class OpenEdgeGraphDeleteActions
{
    internal static void Configure(ModelBuilder builder, bool clientCascade)
    {
        foreach (IMutableForeignKey key in builder.Model.GetEntityTypes().SelectMany(type => type.GetDeclaredForeignKeys()))
        {
            if (!key.IsOwnership && (key.DeleteBehavior == DeleteBehavior.SetNull
                    || (!clientCascade && key.DeleteBehavior == DeleteBehavior.Cascade)))
            {
                key.UseOpenEdgeSaveChangesCascade(key.DeleteBehavior);
            }
        }

        // EF's client-cascade variant still expects SET NULL for untracked optional dependents.
        OpenEdgeClientCascades.Configure(builder);
    }
}
