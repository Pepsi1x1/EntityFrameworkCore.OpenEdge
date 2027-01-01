using EFCore.OpenEdge.SpecificationTests.Fixtures;

namespace EFCore.OpenEdge.SpecificationTests.ChangeTracking;

/// <summary>Runs the EF Core Serialization specifications on OpenEdge.</summary>
public sealed class SerializationOpenEdgeTest(OpenEdgeF1Fixture fixture)
    : Microsoft.EntityFrameworkCore.SerializationTestBase<OpenEdgeF1Fixture>(fixture);
