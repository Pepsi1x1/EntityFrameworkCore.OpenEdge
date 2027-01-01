using Microsoft.EntityFrameworkCore.Query.Translations;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's Miscellaneous translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeMiscellaneousTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : MiscellaneousTranslationsRelationalTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
