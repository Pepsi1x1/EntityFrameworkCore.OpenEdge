using Microsoft.EntityFrameworkCore.Query.Translations.Temporal;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's DateOnly translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeDateOnlyTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : DateOnlyTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
