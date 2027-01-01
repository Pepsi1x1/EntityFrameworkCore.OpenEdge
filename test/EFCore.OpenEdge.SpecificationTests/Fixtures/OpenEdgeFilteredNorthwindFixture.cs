using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the NorthwindQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeFilteredNorthwindFixture : Microsoft.EntityFrameworkCore.Query.NorthwindQueryRelationalFixture<Microsoft.EntityFrameworkCore.Query.NorthwindQueryFiltersCustomizer>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
