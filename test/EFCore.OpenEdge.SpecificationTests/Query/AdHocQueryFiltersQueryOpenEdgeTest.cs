using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core AdHocQueryFiltersQuery specifications on OpenEdge.</summary>
public sealed class AdHocQueryFiltersQueryOpenEdgeTest(Microsoft.EntityFrameworkCore.NonSharedFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.AdHocQueryFiltersQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
