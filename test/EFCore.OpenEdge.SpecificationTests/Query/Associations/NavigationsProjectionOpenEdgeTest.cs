using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core NavigationsProjection specifications on OpenEdge.</summary>
public sealed class NavigationsProjectionOpenEdgeTest(OpenEdgeNavigationsFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.Navigations.NavigationsProjectionRelationalTestBase<OpenEdgeNavigationsFixture>(fixture, output);
