using Microsoft.EntityFrameworkCore.Query.Translations;

namespace EFCore.OpenEdge.SpecificationTests.Query.Translations;

/// <summary>Tests missing and null JSON properties on OpenEdge.</summary>
public sealed class JsonTranslationsOpenEdgeTest(OpenEdgeJsonTranslationsFixture fixture)
    : JsonTranslationsRelationalTestBase<OpenEdgeJsonTranslationsFixture>(fixture);
