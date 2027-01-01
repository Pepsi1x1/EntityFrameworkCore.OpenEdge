using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Scaffolding;

/// <summary>Runs the EF Core CompiledModel specifications on OpenEdge.</summary>
public sealed class CompiledModelOpenEdgeTest(Microsoft.EntityFrameworkCore.NonSharedFixture fixture)
    : Microsoft.EntityFrameworkCore.Scaffolding.CompiledModelRelationalTestBase(fixture)
{
    protected override TestHelpers TestHelpers => OpenEdgeTestHelpers.Instance;

    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
