using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core PrimitiveCollectionsQuery specifications on OpenEdge.</summary>
public sealed class PrimitiveCollectionsQueryOpenEdgeTest(OpenEdgePrimitiveCollectionsQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.PrimitiveCollectionsQueryRelationalTestBase<OpenEdgePrimitiveCollectionsQueryFixture>(fixture)
{
    protected override Microsoft.EntityFrameworkCore.DbContextOptionsBuilder SetParameterizedCollectionMode(Microsoft.EntityFrameworkCore.DbContextOptionsBuilder optionsBuilder, Microsoft.EntityFrameworkCore.ParameterTranslationMode parameterizedCollectionMode)
        => optionsBuilder.ConfigureOpenEdge(provider => provider.UseParameterizedCollectionMode(parameterizedCollectionMode));
}
