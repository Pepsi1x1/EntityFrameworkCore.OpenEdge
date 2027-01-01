using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the OptionalDependentQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeOptionalDependentQueryFixture : Microsoft.EntityFrameworkCore.Query.OptionalDependentQueryFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
