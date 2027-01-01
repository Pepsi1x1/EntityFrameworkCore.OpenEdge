using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core CompositeKeysQuery specifications on OpenEdge.</summary>
public sealed class CompositeKeysQueryOpenEdgeTest(OpenEdgeCompositeKeysQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.CompositeKeysQueryRelationalTestBase<OpenEdgeCompositeKeysQueryFixture>(fixture);
