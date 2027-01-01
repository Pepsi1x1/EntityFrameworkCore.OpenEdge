using Microsoft.EntityFrameworkCore.Query.Translations;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's Guid translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeGuidTranslationsTest(OpenEdgeBasicTypesQueryFixture fixture)
        : GuidTranslationsTestBase<OpenEdgeBasicTypesQueryFixture>(fixture)
    {
    }
}
