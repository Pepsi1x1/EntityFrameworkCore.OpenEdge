using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core ComplexJsonSetOperations specifications on OpenEdge.</summary>
public sealed class ComplexJsonSetOperationsOpenEdgeTest(OpenEdgeComplexJsonFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.ComplexJson.ComplexJsonSetOperationsRelationalTestBase<OpenEdgeComplexJsonFixture>(fixture, output);
