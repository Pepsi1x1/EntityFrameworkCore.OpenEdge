using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Checks SQL generation using registered OpenEdge migration services.</summary>
public sealed class MigrationsSqlGeneratorOpenEdgeTest : MigrationsSqlGeneratorTestBase
{
    /// <summary>Builds the provider services used for SQL generation.</summary>
    public MigrationsSqlGeneratorOpenEdgeTest()
        : base(OpenEdgeTestHelpers.Instance, new ServiceCollection(),
            new DbContextOptionsBuilder().UseOpenEdge("DSN=MigrationSql").Options)
    {
    }

    protected override string GetGeometryCollectionStoreType() => "geometrycollection";
}
