using Microsoft.EntityFrameworkCore.Query;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Provides the Northwind SQL executor model, including its custom value converter.</summary>
public sealed class OpenEdgeSqlExecutorFixture : OpenEdgeNorthwindProcedures<SqlExecutorModelCustomizer>;
