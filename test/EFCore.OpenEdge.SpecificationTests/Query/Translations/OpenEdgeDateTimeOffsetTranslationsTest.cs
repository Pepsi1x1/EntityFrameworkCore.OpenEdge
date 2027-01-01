using Microsoft.EntityFrameworkCore.Query.Translations.Temporal;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's DateTimeOffset translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeDateTimeOffsetTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : DateTimeOffsetTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
