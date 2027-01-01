using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core NavigationsInclude specifications on OpenEdge.</summary>
public sealed class NavigationsIncludeOpenEdgeTest(OpenEdgeNavigationsFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.Navigations.NavigationsIncludeRelationalTestBase<OpenEdgeNavigationsFixture>(fixture, output);
