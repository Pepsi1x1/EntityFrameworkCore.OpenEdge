using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the TPCRelationshipsQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeTPCRelationshipsQueryFixture : Microsoft.EntityFrameworkCore.Query.Inheritance.TPCRelationshipsQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
