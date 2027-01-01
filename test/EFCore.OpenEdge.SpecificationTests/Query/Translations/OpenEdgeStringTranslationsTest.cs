using Microsoft.EntityFrameworkCore.Query.Translations;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's String translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeStringTranslationsTest(OpenEdgeScalarFunctionsQueryFixture fixture)
        : StringTranslationsRelationalTestBase<OpenEdgeScalarFunctionsQueryFixture>(fixture)
    {
    }
}
