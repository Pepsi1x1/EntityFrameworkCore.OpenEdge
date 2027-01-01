namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct Decimal values for the relational type specifications.</summary>
public sealed class OpenEdgeDecimalTypeFixture : OpenEdgeJsonTypeFixture<decimal>
{
    public override decimal Value => 456.75m;

    public override decimal OtherValue => -14.50m;
}
