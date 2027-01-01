using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPTInheritanceJsonQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPTInheritanceJsonQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTInheritanceJsonQueryRelationalFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
