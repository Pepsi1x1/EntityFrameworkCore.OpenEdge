using Microsoft.EntityFrameworkCore.Query.Translations.Operators;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's ComparisonOperator translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeComparisonOperatorTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : ComparisonOperatorTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
