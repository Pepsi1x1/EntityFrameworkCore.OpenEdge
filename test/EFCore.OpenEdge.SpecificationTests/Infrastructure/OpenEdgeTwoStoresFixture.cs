using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Provides distinct SQL stores for database switching tests.</summary>
public sealed class OpenEdgeTwoStoresFixture : ServiceProviderFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
