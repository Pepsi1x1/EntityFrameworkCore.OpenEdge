using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core CompositeKeysSplitQuery specifications on OpenEdge.</summary>
public sealed class CompositeKeysSplitQueryOpenEdgeTest(OpenEdgeCompositeKeysQueryFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.CompositeKeysSplitQueryRelationalTestBase<OpenEdgeCompositeKeysQueryFixture>(fixture);
