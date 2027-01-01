using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the InheritanceRelationshipsQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeInheritanceRelationshipsQueryFixture : Microsoft.EntityFrameworkCore.Query.InheritanceRelationshipsQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
