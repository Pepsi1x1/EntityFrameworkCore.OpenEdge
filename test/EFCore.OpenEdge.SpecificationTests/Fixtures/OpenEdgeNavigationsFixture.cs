using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the Navigations model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeNavigationsFixture : Microsoft.EntityFrameworkCore.Query.Associations.Navigations.NavigationsRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
