using Microsoft.EntityFrameworkCore.Query.Translations.Operators;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's ArithmeticOperator translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeArithmeticOperatorTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : ArithmeticOperatorTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
