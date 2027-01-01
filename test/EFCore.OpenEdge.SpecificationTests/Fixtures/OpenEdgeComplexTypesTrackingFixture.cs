using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ComplexTypesTracking model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeComplexTypesTrackingFixture : Microsoft.EntityFrameworkCore.ComplexTypesTrackingRelationalTestBase<OpenEdgeComplexTypesTrackingFixture>.RelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
