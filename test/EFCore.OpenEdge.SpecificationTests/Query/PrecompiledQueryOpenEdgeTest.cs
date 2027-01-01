using Microsoft.EntityFrameworkCore.Query;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Checks query generation during EF design-time compilation.</summary>
public sealed class PrecompiledQueryOpenEdgeTest(OpenEdgePrecompiledQueryFixture fixture, ITestOutputHelper output)
    : PrecompiledQueryRelationalTestBase(fixture, output), IClassFixture<OpenEdgePrecompiledQueryFixture>;
