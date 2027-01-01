using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPCInheritanceQueryFixture model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPCInheritanceQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCInheritanceQueryFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
