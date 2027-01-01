using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ComplexTypeQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeComplexTypeQueryFixture : Microsoft.EntityFrameworkCore.Query.ComplexTypeQueryRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
