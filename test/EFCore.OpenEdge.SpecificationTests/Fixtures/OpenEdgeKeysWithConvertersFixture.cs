using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the KeysWithConverters model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeKeysWithConvertersFixture : Microsoft.EntityFrameworkCore.KeysWithConvertersTestBase<OpenEdgeKeysWithConvertersFixture>.KeysWithConvertersFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
