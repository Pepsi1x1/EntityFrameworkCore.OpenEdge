using System.Reflection;
using EntityFrameworkCore.OpenEdge.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Validates public provider APIs and provider services.</summary>
public sealed class ApiConsistencyOpenEdgeTest(OpenEdgeApiFixture fixture)
    : ApiConsistencyTestBase<OpenEdgeApiFixture>(fixture)
{
    protected override Assembly TargetAssembly => typeof(OpenEdgeServiceCollectionExtensions).Assembly;

    protected override void AddServices(ServiceCollection services) => services.AddEntityFrameworkOpenEdge();
}
