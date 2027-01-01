using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Provides an isolated OpenEdge store for Snapshot relationship fixup.</summary>
public sealed class OpenEdgeMonsterSnapshotFixture
    : MonsterFixupTestBase<OpenEdgeMonsterSnapshotFixture>.MonsterFixupSnapshotFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
