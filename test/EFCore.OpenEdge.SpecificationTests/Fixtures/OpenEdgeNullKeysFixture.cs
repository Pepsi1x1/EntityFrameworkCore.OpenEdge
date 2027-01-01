using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the NullKeys model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeNullKeysFixture : Microsoft.EntityFrameworkCore.Query.NullKeysTestBase<OpenEdgeNullKeysFixture>.NullKeysFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
