using Microsoft.EntityFrameworkCore.Types;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Runs the EF relational String specifications against OpenEdge.</summary>
public sealed class StringTypeOpenEdgeTest(OpenEdgeStringTypeFixture fixture, ITestOutputHelper output)
    : RelationalTypeTestBase<string, OpenEdgeStringTypeFixture>(fixture, output);
