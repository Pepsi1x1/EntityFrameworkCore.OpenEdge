using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Types;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct Boolean values for the relational type specifications.</summary>
public sealed class OpenEdgeBooleanTypeFixture : RelationalTypeFixtureBase<bool>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    public override bool Value => true;

    public override bool OtherValue => false;
}
