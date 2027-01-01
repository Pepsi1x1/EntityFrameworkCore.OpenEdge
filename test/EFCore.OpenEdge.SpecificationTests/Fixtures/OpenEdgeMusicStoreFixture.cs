using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the MusicStore model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeMusicStoreFixture : Microsoft.EntityFrameworkCore.MusicStoreTestBase<OpenEdgeMusicStoreFixture>.MusicStoreFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
