using Microsoft.EntityFrameworkCore.Query.Translations.Temporal;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's TimeSpan translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeTimeSpanTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : TimeSpanTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
