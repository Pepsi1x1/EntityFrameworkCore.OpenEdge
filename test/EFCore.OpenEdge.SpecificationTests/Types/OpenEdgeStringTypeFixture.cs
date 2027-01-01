using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Types;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct String values for the relational type specifications.</summary>
public sealed class OpenEdgeStringTypeFixture : RelationalTypeFixtureBase<string>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    public override string Value => "OpenEdge";

    public override string OtherValue => "O'Brien";
}
