using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Types;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct Int64 values for the relational type specifications.</summary>
public sealed class OpenEdgeInt64TypeFixture : RelationalTypeFixtureBase<long>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    public override long Value => 372036854775808L;

    public override long OtherValue => -372036854775809L;
}
