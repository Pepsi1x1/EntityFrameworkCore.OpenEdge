using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ProxyGraphUpdates model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeProxyGraphUpdatesFixture : Microsoft.EntityFrameworkCore.ProxyGraphUpdatesTestBase<OpenEdgeProxyGraphUpdatesFixture>.ProxyGraphUpdatesFixtureBase
{
    protected override string StoreName => nameof(OpenEdgeProxyGraphUpdatesFixture);

    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
