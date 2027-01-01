using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Provides an isolated OpenEdge store for ChangedOnly relationship fixup.</summary>
public sealed class OpenEdgeMonsterChangedOnlyFixture
    : MonsterFixupTestBase<OpenEdgeMonsterChangedOnlyFixture>.MonsterFixupChangedOnlyFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
