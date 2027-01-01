using Microsoft.EntityFrameworkCore.Types;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Runs the EF relational Int16 specifications against OpenEdge.</summary>
public sealed class Int16TypeOpenEdgeTest(OpenEdgeInt16TypeFixture fixture, ITestOutputHelper output)
    : RelationalTypeTestBase<short, OpenEdgeInt16TypeFixture>(fixture, output);
