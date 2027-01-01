using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core MusicStore specifications on OpenEdge.</summary>
public sealed class MusicStoreOpenEdgeTest(OpenEdgeMusicStoreFixture fixture)
    : Microsoft.EntityFrameworkCore.MusicStoreTestBase<OpenEdgeMusicStoreFixture>(fixture);
