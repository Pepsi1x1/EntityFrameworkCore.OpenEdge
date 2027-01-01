using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Types;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct Int16 values for the relational type specifications.</summary>
public sealed class OpenEdgeInt16TypeFixture : RelationalTypeFixtureBase<short>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    public override short Value => 321;

    public override short OtherValue => -123;
}
