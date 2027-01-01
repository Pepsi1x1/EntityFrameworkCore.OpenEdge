using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Tests precompilation of ad hoc EF models against OpenEdge.</summary>
public sealed class AdHocPrecompiledQueryOpenEdgeTest(NonSharedFixture fixture, ITestOutputHelper output)
    : AdHocPrecompiledQueryRelationalTestBase(fixture, output)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;
    protected override PrecompiledQueryTestHelpers PrecompiledQueryTestHelpers => OpenEdgePrecompiledQueryHelpers.Instance;
}
