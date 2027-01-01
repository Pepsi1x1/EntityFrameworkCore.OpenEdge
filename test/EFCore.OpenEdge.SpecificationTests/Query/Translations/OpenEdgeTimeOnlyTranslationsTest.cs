using Microsoft.EntityFrameworkCore.Query.Translations.Temporal;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's TimeOnly translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeTimeOnlyTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : TimeOnlyTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
