using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core KeysWithConverters specifications on OpenEdge.</summary>
public sealed class KeysWithConvertersOpenEdgeTest(OpenEdgeKeysWithConvertersFixture fixture)
    : Microsoft.EntityFrameworkCore.KeysWithConvertersTestBase<OpenEdgeKeysWithConvertersFixture>(fixture);
