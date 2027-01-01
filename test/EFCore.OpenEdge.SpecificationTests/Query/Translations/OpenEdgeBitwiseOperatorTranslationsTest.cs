using Microsoft.EntityFrameworkCore.Query.Translations.Operators;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's BitwiseOperator translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeBitwiseOperatorTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : BitwiseOperatorTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
