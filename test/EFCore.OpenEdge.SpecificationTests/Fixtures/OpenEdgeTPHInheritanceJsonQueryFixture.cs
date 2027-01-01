using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPHInheritanceJsonQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPHInheritanceJsonQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPHInheritanceJsonQueryRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
