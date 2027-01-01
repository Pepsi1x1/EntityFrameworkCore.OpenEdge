using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the GearsOfWarQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeGearsOfWarQueryFixture : Microsoft.EntityFrameworkCore.Query.GearsOfWarQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
