namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct String values for the relational type specifications.</summary>
public sealed class OpenEdgeStringTypeFixture : OpenEdgeJsonTypeFixture<string>
{
    public override string Value => "OpenEdge";

    public override string OtherValue => "O'Brien";
}
