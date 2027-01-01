using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore.Query;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Exercises relational mapping and query materialization.</summary>
public sealed class MappingQueryOpenEdgeTest(OpenEdgeMappingFixture fixture)
    : MappingQueryTestBase<OpenEdgeMappingFixture>(fixture);
