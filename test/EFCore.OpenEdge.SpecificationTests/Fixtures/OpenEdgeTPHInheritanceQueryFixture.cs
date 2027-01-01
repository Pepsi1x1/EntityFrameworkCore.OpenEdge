using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPHInheritanceQueryFixture model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPHInheritanceQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPHInheritanceQueryFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
