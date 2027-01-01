using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core NotificationEntities specifications on OpenEdge.</summary>
public sealed class NotificationEntitiesOpenEdgeTest(OpenEdgeNotificationEntitiesFixture fixture)
    : Microsoft.EntityFrameworkCore.NotificationEntitiesTestBase<OpenEdgeNotificationEntitiesFixture>(fixture);
