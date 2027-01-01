using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Microsoft.EntityFrameworkCore.Update;

namespace EFCore.OpenEdge.SpecificationTests.Update;

/// <summary>Provides the relational update model on OpenEdge.</summary>
public sealed class OpenEdgeUpdatesFixture : UpdatesRelationalTestBase<OpenEdgeUpdatesFixture>.UpdatesRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
}
