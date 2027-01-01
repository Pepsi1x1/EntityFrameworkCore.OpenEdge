using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query.Associations;

/// <summary>Runs the EF Core NavigationsMiscellaneous specifications on OpenEdge.</summary>
public sealed class NavigationsMiscellaneousOpenEdgeTest(OpenEdgeNavigationsFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.Query.Associations.Navigations.NavigationsMiscellaneousRelationalTestBase<OpenEdgeNavigationsFixture>(fixture, output);
