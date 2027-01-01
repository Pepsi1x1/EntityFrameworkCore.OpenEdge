using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.Update;

/// <summary>Runs the EF Core StoreValueGeneration specifications on OpenEdge.</summary>
public sealed class StoreValueGenerationOpenEdgeTest(OpenEdgeStoreValueGenerationFixture fixture)
    : Microsoft.EntityFrameworkCore.Update.StoreValueGenerationTestBase<OpenEdgeStoreValueGenerationFixture>(fixture);
