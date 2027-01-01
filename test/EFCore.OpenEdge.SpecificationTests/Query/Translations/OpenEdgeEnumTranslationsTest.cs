using Microsoft.EntityFrameworkCore.Query.Translations;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's Enum translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeEnumTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : EnumTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
