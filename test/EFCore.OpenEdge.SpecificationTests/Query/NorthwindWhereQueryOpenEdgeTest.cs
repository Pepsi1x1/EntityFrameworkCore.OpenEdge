using Microsoft.EntityFrameworkCore.Query;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Exercises EF's Northwind predicate tests against OpenEdge.</summary>
public sealed class NorthwindWhereQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : NorthwindWhereQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture);
