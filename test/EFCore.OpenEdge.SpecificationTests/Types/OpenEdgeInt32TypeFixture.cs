namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct Int32 values for the relational type specifications.</summary>
public sealed class OpenEdgeInt32TypeFixture : OpenEdgeJsonTypeFixture<int>
{
    public override int Value => 42;

    public override int OtherValue => -77;
}
