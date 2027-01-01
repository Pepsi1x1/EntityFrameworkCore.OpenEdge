using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ConcurrencyDetector model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeConcurrencyDetectorFixture : Microsoft.EntityFrameworkCore.ConcurrencyDetectorTestBase<OpenEdgeConcurrencyDetectorFixture>.ConcurrencyDetectorFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
