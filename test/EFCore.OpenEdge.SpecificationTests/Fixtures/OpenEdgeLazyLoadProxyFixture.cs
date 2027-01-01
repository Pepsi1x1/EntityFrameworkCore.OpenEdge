using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the LazyLoadProxy model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeLazyLoadProxyFixture : Microsoft.EntityFrameworkCore.LazyLoadProxyRelationalTestBase<OpenEdgeLazyLoadProxyFixture>.LoadRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
