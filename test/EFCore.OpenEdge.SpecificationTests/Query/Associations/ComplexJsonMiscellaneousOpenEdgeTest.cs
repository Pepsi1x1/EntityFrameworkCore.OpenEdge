using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core ComplexJsonMiscellaneous specifications on OpenEdge.</summary>
public sealed class ComplexJsonMiscellaneousOpenEdgeTest(OpenEdgeComplexJsonFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.ComplexJson.ComplexJsonMiscellaneousRelationalTestBase<OpenEdgeComplexJsonFixture>(fixture, output);
