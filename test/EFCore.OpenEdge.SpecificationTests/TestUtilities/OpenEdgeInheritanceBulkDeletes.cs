using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.TestModels.InheritanceModel;

namespace EFCore.OpenEdge.SpecificationTests.TestUtilities;

/// <summary>Enables EF's required country-to-animal delete behavior for the inheritance bulk suites.</summary>
internal static class OpenEdgeInheritanceBulkDeletes
{
    internal static void Configure(ModelBuilder builder)
    {
        IMutableEntityType animal = builder.Entity<Animal>().Metadata;
        IMutableForeignKey relationship = animal.GetForeignKeys().Single(key =>
            key.PrincipalEntityType.ClrType == typeof(Country) && key.Properties is [{ Name: nameof(Animal.CountryId) }]);
        relationship.UseOpenEdgeBulkDeleteCascade();
    }
}
