namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct Int16 values for the relational type specifications.</summary>
public sealed class OpenEdgeInt16TypeFixture : OpenEdgeJsonTypeFixture<short>
{
    public override short Value => 321;

    public override short OtherValue => -123;
}
