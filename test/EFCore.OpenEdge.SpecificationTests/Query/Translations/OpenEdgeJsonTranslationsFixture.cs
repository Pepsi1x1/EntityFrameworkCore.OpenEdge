using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Query.Translations;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations;

/// <summary>Removes the optional null field from the compact EF seed document.</summary>
public sealed class OpenEdgeJsonTranslationsFixture
    : JsonTranslationsRelationalTestBase<OpenEdgeJsonTranslationsFixture>.JsonTranslationsQueryFixtureBase
{
    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    protected override string RemoveJsonProperty(string column, string property)
    {
        string escapedProperty = property.Replace("'", "''");
        return $"REPLACE({column}, ',\"{escapedProperty}\":null', '')";
    }
}
