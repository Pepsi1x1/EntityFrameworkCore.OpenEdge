using EFCore.OpenEdge.SpecificationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Infrastructure;

/// <summary>Exercises transaction interception on the OpenEdge provider.</summary>
public sealed class TransactionInterceptionOpenEdgeTest(OpenEdgeInterceptionFixture fixture)
    : TransactionInterceptionTestBase(fixture), IClassFixture<OpenEdgeInterceptionFixture>;
