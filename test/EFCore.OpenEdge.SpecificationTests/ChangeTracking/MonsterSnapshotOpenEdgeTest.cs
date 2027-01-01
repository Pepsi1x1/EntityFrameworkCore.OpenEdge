using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Verifies relationship fixup with EF's Snapshot tracking strategy.</summary>
public sealed class MonsterSnapshotOpenEdgeTest(OpenEdgeMonsterSnapshotFixture fixture)
    : MonsterFixupTestBase<OpenEdgeMonsterSnapshotFixture>(fixture);
