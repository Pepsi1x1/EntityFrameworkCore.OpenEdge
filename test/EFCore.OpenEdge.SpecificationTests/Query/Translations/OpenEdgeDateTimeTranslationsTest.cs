using Microsoft.EntityFrameworkCore.Query.Translations.Temporal;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's DateTime translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeDateTimeTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : DateTimeTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
