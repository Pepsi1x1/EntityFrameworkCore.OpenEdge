using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core ComplexJsonBulkUpdate specifications on OpenEdge.</summary>
public sealed class ComplexJsonBulkUpdateOpenEdgeTest(OpenEdgeComplexJsonFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.ComplexJson.ComplexJsonBulkUpdateRelationalTestBase<OpenEdgeComplexJsonFixture>(fixture, output);
