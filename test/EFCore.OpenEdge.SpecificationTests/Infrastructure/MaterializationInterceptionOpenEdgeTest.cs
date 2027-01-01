using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Exercises synchronous and asynchronous materialization interceptors.</summary>
public sealed class MaterializationInterceptionOpenEdgeTest(NonSharedFixture fixture)
    : MaterializationInterceptionTestBase<OpenEdgeLibraryContext>(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
