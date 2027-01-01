using Microsoft.EntityFrameworkCore;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Uses EF's API consistency rules for the public OpenEdge assembly.</summary>
public sealed class OpenEdgeApiFixture : ApiConsistencyTestBase<OpenEdgeApiFixture>.ApiConsistencyFixtureBase;
