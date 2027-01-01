using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Types;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct Decimal values for the relational type specifications.</summary>
public sealed class OpenEdgeDecimalTypeFixture : RelationalTypeFixtureBase<decimal>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    public override decimal Value => 456.75m;

    public override decimal OtherValue => -14.50m;
}
