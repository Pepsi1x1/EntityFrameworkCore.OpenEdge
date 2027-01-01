using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPTManyToManyQuery specifications on OpenEdge.</summary>
public sealed class TPTManyToManyQueryOpenEdgeTest(OpenEdgeTPTManyToManyQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTManyToManyQueryRelationalTestBase<OpenEdgeTPTManyToManyQueryFixture>(fixture);
