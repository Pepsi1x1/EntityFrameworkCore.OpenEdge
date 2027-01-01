using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Seeds the standard Northwind model using OpenEdge tables.</summary>
public sealed class OpenEdgeNorthwindQueryFixture : NorthwindQueryRelationalFixture<NoopModelCustomizer>
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
