using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the Load model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeLoadFixture : Microsoft.EntityFrameworkCore.LoadTestBase<OpenEdgeLoadFixture>.LoadFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
