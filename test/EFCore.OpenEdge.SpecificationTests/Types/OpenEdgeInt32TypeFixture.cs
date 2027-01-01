using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Types;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct Int32 values for the relational type specifications.</summary>
public sealed class OpenEdgeInt32TypeFixture : RelationalTypeFixtureBase<int>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    public override int Value => 42;

    public override int OtherValue => -77;
}
