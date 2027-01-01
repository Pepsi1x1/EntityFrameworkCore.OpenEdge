namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct Boolean values for the relational type specifications.</summary>
public sealed class OpenEdgeBooleanTypeFixture : OpenEdgeJsonTypeFixture<bool>
{
    public override bool Value => true;

    public override bool OtherValue => false;
}
