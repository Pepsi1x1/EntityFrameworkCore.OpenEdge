using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPCManyToManyQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPCManyToManyQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCManyToManyQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
