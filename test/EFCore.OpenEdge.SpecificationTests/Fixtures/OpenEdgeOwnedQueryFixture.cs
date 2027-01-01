using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Provides the OwnedQuery model on the disposable OpenEdge test store.</summary>
public sealed class OpenEdgeOwnedQueryFixture : Microsoft.EntityFrameworkCore.Query.OwnedQueryRelationalTestBase<OpenEdgeOwnedQueryFixture>.RelationalOwnedQueryFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
