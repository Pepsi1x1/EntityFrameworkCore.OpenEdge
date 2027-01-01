using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the NotificationEntities model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeNotificationEntitiesFixture : Microsoft.EntityFrameworkCore.NotificationEntitiesTestBase<OpenEdgeNotificationEntitiesFixture>.NotificationEntitiesFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
