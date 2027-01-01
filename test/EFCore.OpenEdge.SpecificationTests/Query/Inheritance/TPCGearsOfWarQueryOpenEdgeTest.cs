using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Inheritance;

/// <summary>Runs the EF Core TPCGearsOfWarQuery specifications on OpenEdge.</summary>
public sealed class TPCGearsOfWarQueryOpenEdgeTest(OpenEdgeTPCGearsOfWarQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCGearsOfWarQueryRelationalTestBase<OpenEdgeTPCGearsOfWarQueryFixture>(fixture);
