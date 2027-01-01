using Microsoft.EntityFrameworkCore.Types;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Types;

/// <summary>Runs the EF relational Guid specifications against OpenEdge.</summary>
public sealed class GuidTypeOpenEdgeTest(OpenEdgeGuidTypeFixture fixture, ITestOutputHelper output)
    : RelationalTypeTestBase<System.Guid, OpenEdgeGuidTypeFixture>(fixture, output);
