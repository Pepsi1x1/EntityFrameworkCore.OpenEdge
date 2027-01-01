using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core LazyLoadProxy specifications on OpenEdge.</summary>
public sealed class LazyLoadProxyOpenEdgeTest(OpenEdgeLazyLoadProxyFixture fixture)
    : Microsoft.EntityFrameworkCore.LazyLoadProxyRelationalTestBase<OpenEdgeLazyLoadProxyFixture>(fixture);
