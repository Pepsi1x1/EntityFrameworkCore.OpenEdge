using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using EntityFrameworkCore.OpenEdge.NetTopologySuite;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core JsonTypes specifications on OpenEdge.</summary>
public sealed class JsonTypesOpenEdgeTest(Microsoft.EntityFrameworkCore.NonSharedFixture fixture)
    : Microsoft.EntityFrameworkCore.JsonTypesRelationalTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override IServiceCollection AddServices(IServiceCollection serviceCollection)
        => base.AddServices(serviceCollection).AddEntityFrameworkOpenEdgeNetTopologySuite();
}
