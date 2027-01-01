using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Provides an isolated OpenEdge store for ChangedChanging relationship fixup.</summary>
public sealed class OpenEdgeMonsterChangedChangingFixture
    : MonsterFixupTestBase<OpenEdgeMonsterChangedChangingFixture>.MonsterFixupChangedChangingFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
