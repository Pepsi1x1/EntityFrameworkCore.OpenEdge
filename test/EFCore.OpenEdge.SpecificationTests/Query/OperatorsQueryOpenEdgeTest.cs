using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Runs the EF Core OperatorsQuery specifications on OpenEdge.</summary>
public sealed class OperatorsQueryOpenEdgeTest(Microsoft.EntityFrameworkCore.NonSharedFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.OperatorsQueryTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
