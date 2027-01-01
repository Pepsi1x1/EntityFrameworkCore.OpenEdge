using Microsoft.EntityFrameworkCore.Query.Translations.Operators;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's LogicalOperator translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeLogicalOperatorTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : LogicalOperatorTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
