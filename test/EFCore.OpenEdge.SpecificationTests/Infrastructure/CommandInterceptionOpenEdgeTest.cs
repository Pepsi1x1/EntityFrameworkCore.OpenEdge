using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Exercises command interception on the OpenEdge provider.</summary>
public sealed class CommandInterceptionOpenEdgeTest(OpenEdgeInterceptionFixture fixture)
    : CommandInterceptionTestBase(fixture), IClassFixture<OpenEdgeInterceptionFixture>;
