using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ComplexNavigationsQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeComplexNavigationsQueryFixture : Microsoft.EntityFrameworkCore.Query.ComplexNavigationsQueryRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
