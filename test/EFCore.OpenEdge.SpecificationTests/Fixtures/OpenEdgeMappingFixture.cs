using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Uses the fixture owner's schema when mapping entities.</summary>
public sealed class OpenEdgeMappingFixture : MappingQueryTestBase<OpenEdgeMappingFixture>.MappingQueryFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;
    protected override string DatabaseSchema => "EFSPEC_MAPPING";
}
