using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPTGearsOfWarQuery specifications on OpenEdge.</summary>
public sealed class TPTGearsOfWarQueryOpenEdgeTest(OpenEdgeTPTGearsOfWarQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTGearsOfWarQueryRelationalTestBase<OpenEdgeTPTGearsOfWarQueryFixture>(fixture);
