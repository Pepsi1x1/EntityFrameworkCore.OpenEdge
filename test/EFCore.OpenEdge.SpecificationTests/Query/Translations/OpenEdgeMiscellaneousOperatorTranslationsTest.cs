using Microsoft.EntityFrameworkCore.Query.Translations.Operators;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's MiscellaneousOperator translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeMiscellaneousOperatorTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : MiscellaneousOperatorTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
