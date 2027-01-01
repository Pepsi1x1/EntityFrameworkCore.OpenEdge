using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Query;

/// <summary>Provides the OpenEdge procedures for the Northwind FromSql specifications.</summary>
public sealed class OpenEdgeFromSqlSprocFixture : OpenEdgeNorthwindProcedures<NoopModelCustomizer>;
