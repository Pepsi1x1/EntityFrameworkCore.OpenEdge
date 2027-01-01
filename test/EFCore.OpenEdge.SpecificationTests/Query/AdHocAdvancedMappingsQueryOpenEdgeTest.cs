using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core AdHocAdvancedMappingsQuery specifications on OpenEdge.</summary>
public sealed class AdHocAdvancedMappingsQueryOpenEdgeTest(Microsoft.EntityFrameworkCore.NonSharedFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.AdHocAdvancedMappingsQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
