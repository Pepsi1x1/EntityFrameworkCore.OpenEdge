using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPTManyToManyNoTrackingQuery specifications on OpenEdge.</summary>
public sealed class TPTManyToManyNoTrackingQueryOpenEdgeTest(OpenEdgeTPTManyToManyQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTManyToManyNoTrackingQueryRelationalTestBase<OpenEdgeTPTManyToManyQueryFixture>(fixture);
