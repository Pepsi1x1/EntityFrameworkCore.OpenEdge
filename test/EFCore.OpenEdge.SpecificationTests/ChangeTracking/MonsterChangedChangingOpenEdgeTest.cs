using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Verifies relationship fixup with EF's ChangedChanging tracking strategy.</summary>
public sealed class MonsterChangedChangingOpenEdgeTest(OpenEdgeMonsterChangedChangingFixture fixture)
    : MonsterFixupTestBase<OpenEdgeMonsterChangedChangingFixture>(fixture);
