using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Verifies relationship fixup with EF's ChangedOnly tracking strategy.</summary>
public sealed class MonsterChangedOnlyOpenEdgeTest(OpenEdgeMonsterChangedOnlyFixture fixture)
    : MonsterFixupTestBase<OpenEdgeMonsterChangedOnlyFixture>(fixture);
