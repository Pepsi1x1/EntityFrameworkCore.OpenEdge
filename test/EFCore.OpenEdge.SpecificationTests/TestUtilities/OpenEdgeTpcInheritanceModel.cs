using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestModels.InheritanceModel;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities;

/// <summary>Shares the OpenEdge mappings for EF's TPC inheritance query and update fixtures.</summary>
internal static class OpenEdgeTpcInheritanceModel
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        // Abstract roots have no table. Allocate keys on the client from one sequence
        // per hierarchy so different concrete tables never assign the same key.
        string animals = modelBuilder.Model.GetDefaultSchema() + "_A";
        string drinks = modelBuilder.Model.GetDefaultSchema() + "_D";
        modelBuilder.HasSequence<int>(animals, "PUB");
        modelBuilder.HasSequence<int>(drinks, "PUB");
        modelBuilder.Entity<Animal>().Property(animal => animal.Id)
            .UseOpenEdgeSequence(animals, "PUB").ValueGeneratedNever();
        modelBuilder.Entity<Drink>().Property(drink => drink.Id)
            .UseOpenEdgeSequence(drinks, "PUB").ValueGeneratedNever();

        OpenEdgeClientCascades.Configure(modelBuilder);
    }
}
