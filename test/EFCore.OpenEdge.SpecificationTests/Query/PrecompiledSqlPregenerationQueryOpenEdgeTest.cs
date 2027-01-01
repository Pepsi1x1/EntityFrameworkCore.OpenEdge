using Microsoft.EntityFrameworkCore.Query;
using Xunit;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Checks query generation during EF design-time compilation.</summary>
public sealed class PrecompiledSqlPregenerationQueryOpenEdgeTest(OpenEdgePrecompiledSqlPregenerationQueryFixture fixture, ITestOutputHelper output)
    : PrecompiledSqlPregenerationQueryRelationalTestBase(fixture, output), IClassFixture<OpenEdgePrecompiledSqlPregenerationQueryFixture>;
