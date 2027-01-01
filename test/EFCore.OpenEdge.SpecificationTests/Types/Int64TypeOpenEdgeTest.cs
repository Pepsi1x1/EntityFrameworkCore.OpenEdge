using Microsoft.EntityFrameworkCore.Types;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Runs the EF relational Int64 specifications against OpenEdge.</summary>
public sealed class Int64TypeOpenEdgeTest(OpenEdgeInt64TypeFixture fixture, ITestOutputHelper output)
    : RelationalTypeTestBase<long, OpenEdgeInt64TypeFixture>(fixture, output);
