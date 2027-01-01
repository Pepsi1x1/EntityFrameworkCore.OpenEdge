using Microsoft.EntityFrameworkCore.Query.Translations;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations
{
    /// <summary>Executes EF Core's ByteArray translation specifications against OpenEdge.</summary>
    public sealed class OpenEdgeByteArrayTranslationsTest(OpenEdgeByteArrayQueryFixture fixture)
        : ByteArrayTranslationsTestBase<OpenEdgeByteArrayQueryFixture>(fixture)
    {
    }
}
