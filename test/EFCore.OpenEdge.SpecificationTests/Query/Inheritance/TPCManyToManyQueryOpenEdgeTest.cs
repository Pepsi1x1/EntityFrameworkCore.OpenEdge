using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPCManyToManyQuery specifications on OpenEdge.</summary>
public sealed class TPCManyToManyQueryOpenEdgeTest(OpenEdgeTPCManyToManyQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCManyToManyQueryRelationalTestBase<OpenEdgeTPCManyToManyQueryFixture>(fixture);
