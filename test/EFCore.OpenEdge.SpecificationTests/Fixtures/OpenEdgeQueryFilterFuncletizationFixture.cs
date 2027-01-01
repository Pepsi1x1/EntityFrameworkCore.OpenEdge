using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the QueryFilterFuncletization model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeQueryFilterFuncletizationFixture : Microsoft.EntityFrameworkCore.Query.QueryFilterFuncletizationFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
