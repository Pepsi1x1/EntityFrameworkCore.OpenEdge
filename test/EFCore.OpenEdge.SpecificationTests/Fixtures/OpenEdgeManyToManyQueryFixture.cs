using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the ManyToManyQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeManyToManyQueryFixture : Microsoft.EntityFrameworkCore.Query.ManyToManyQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
