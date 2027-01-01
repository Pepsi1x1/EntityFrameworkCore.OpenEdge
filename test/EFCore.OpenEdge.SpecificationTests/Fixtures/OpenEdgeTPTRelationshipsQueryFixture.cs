using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPTRelationshipsQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPTRelationshipsQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPTRelationshipsQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
