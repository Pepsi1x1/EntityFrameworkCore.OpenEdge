using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EFCore.OpenEdge.SpecificationTests.Migrations;

/// <summary>Applies and re-scaffolds EF Core's relational migration scenarios.</summary>
public sealed class MigrationsOpenEdgeTest(OpenEdgeMigrationsFixture fixture)
    : MigrationsTestBase<OpenEdgeMigrationsFixture>(fixture)
{
    protected override string NonDefaultCollation => "I";

    /// <inheritdoc />
    public override Task Add_required_primitive_collection_with_custom_default_value_sql_to_existing_table()
        => base.Add_required_primitive_collection_with_custom_default_value_sql_to_existing_table_core("'[3, 2, 1]'");

    /// <inheritdoc />
    public override Task Add_required_primitve_collection_with_custom_default_value_sql_to_existing_table()
        => base.Add_required_primitve_collection_with_custom_default_value_sql_to_existing_table_core("'[3, 2, 1]'");
}
