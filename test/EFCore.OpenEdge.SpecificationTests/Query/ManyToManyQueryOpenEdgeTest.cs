using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core ManyToManyQuery specifications on OpenEdge.</summary>
public sealed class ManyToManyQueryOpenEdgeTest(OpenEdgeManyToManyQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.ManyToManyQueryRelationalTestBase<OpenEdgeManyToManyQueryFixture>(fixture);
