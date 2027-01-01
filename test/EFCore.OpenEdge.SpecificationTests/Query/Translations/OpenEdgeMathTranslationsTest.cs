using Microsoft.EntityFrameworkCore.Query.Translations;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's Math translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeMathTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : MathTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
