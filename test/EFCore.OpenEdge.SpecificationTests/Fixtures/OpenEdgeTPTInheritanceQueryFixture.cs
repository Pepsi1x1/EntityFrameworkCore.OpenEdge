using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPTInheritanceQueryFixture model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPTInheritanceQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTInheritanceQueryFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
