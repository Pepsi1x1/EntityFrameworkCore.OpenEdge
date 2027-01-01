using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the OwnedJson model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeOwnedJsonFixture : Microsoft.EntityFrameworkCore.Query.Associations.OwnedJson.OwnedJsonRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
