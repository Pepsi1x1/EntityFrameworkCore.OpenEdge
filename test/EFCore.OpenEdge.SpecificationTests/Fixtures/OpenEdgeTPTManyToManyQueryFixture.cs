using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPTManyToManyQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPTManyToManyQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTManyToManyQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
