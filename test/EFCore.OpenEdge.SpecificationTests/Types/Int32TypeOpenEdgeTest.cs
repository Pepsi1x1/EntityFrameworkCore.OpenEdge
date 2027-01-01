using Microsoft.EntityFrameworkCore.Types;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Runs the EF relational Int32 specifications against OpenEdge.</summary>
public sealed class Int32TypeOpenEdgeTest(OpenEdgeInt32TypeFixture fixture, ITestOutputHelper output)
    : RelationalTypeTestBase<int, OpenEdgeInt32TypeFixture>(fixture, output);
