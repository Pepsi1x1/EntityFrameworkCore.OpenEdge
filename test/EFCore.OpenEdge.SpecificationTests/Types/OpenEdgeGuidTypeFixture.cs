using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Types;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Provides distinct Guid values for the relational type specifications.</summary>
public sealed class OpenEdgeGuidTypeFixture : RelationalTypeFixtureBase<System.Guid>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    public override System.Guid Value => new("12345678-0000-0000-0000-000000000001");

    public override System.Guid OtherValue => new("98765432-0000-0000-0000-000000000002");
}
