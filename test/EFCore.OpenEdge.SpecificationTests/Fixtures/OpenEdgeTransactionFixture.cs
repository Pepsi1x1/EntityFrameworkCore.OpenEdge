using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Creates EF's Transaction model in a dedicated OpenEdge schema.</summary>
public sealed class OpenEdgeTransactionFixture : Microsoft.EntityFrameworkCore.TransactionTestBase<OpenEdgeTransactionFixture>.TransactionFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
