using Microsoft.EntityFrameworkCore.Types;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Runs the EF relational Boolean specifications against OpenEdge.</summary>
public sealed class BooleanTypeOpenEdgeTest(OpenEdgeBooleanTypeFixture fixture, ITestOutputHelper output)
    : RelationalTypeTestBase<bool, OpenEdgeBooleanTypeFixture>(fixture, output);
