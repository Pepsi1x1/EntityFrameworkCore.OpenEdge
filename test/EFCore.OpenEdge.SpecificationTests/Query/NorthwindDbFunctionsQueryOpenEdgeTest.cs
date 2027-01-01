using Microsoft.EntityFrameworkCore.Query;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Checks relational functions including OpenEdge case-sensitive and insensitive collations.</summary>
public sealed class NorthwindDbFunctionsQueryOpenEdgeTest(OpenEdgeNorthwindQueryFixture fixture)
    : NorthwindDbFunctionsQueryRelationalTestBase<OpenEdgeNorthwindQueryFixture>(fixture)
{
    protected override string CaseInsensitiveCollation => "I";
    protected override string CaseSensitiveCollation => "S";
}
