using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the CompositeKeysQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeCompositeKeysQueryFixture : Microsoft.EntityFrameworkCore.Query.CompositeKeysQueryRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
