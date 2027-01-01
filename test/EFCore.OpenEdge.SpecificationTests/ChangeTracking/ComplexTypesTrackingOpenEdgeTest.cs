using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core ComplexTypesTracking specifications on OpenEdge.</summary>
public sealed class ComplexTypesTrackingOpenEdgeTest(OpenEdgeComplexTypesTrackingFixture fixture, Xunit.ITestOutputHelper output)
    : Microsoft.EntityFrameworkCore.ComplexTypesTrackingRelationalTestBase<OpenEdgeComplexTypesTrackingFixture>(fixture, output);
