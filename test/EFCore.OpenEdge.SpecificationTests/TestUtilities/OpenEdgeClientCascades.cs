using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities;

/// <summary>Configures the participating EF fixtures for OpenEdge foreign keys.</summary>
internal static class OpenEdgeClientCascades
{
    internal static void Configure(ModelBuilder builder)
    {
        // Follow EF's GraphUpdatesSqlServerClientCascadeTest fixture. OpenEdge also requires
        // setting optional foreign keys to null on the client. Preserve ownership semantics.
        foreach (IMutableForeignKey foreignKey in builder.Model.GetEntityTypes().SelectMany(type => type.GetDeclaredForeignKeys()))
        {
            if (foreignKey.IsOwnership)
            {
                continue;
            }

            switch (foreignKey.DeleteBehavior)
            {
                case DeleteBehavior.Cascade:
                    foreignKey.DeleteBehavior = DeleteBehavior.ClientCascade;
                    break;
                case DeleteBehavior.SetNull:
                    foreignKey.DeleteBehavior = DeleteBehavior.ClientSetNull;
                    break;
            }
        }
    }
}
