using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EFCore.OpenEdge.FunctionalTests.Integration
{
    /// <summary>Exercises OpenEdge DDL and multi-row migration data.</summary>
    [DbContext(typeof(MigrationContext))]
    [Migration(ID)]
    public sealed class InitialOpenEdgeMigration : Migration
    {
        internal const string ID = "20261231000001_InitialOpenEdge";

        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
            modelBuilder.HasSequence<long>("EF_TEST_SEQUENCE", "PUB").StartsAt(5).IncrementsBy(2);
            modelBuilder.Entity("MigratedRow", entity =>
            {
                entity.ToTable("MIGRATED_TEST_PROVIDER", "PUB");
                entity.Property<int>("Id").ValueGeneratedNever();
                entity.HasKey("Id");
                entity.Property<string>("Label").HasMaxLength(100).IsRequired();
                entity.HasIndex("Label").HasDatabaseName("IX_MIGRATED_TEST_PROVIDER");
            });
        }

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema("PUB");
            migrationBuilder.CreateSequence<long>("EF_TEST_SEQUENCE", "PUB", startValue: 5, incrementBy: 2);
            migrationBuilder.CreateTable(
                name: "MIGRATED_TEST_PROVIDER",
                schema: "PUB",
                columns: table => new
                {
                    Id = table.Column<int>(nullable: false),
                    Name = table.Column<string>(maxLength: 100, nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_MIGRATED_TEST_PROVIDER", row => row.Id));
            migrationBuilder.InsertData(
                table: "MIGRATED_TEST_PROVIDER",
                schema: "PUB",
                columns: new[] { "Id", "Name" },
                columnTypes: new[] { "integer", "varchar(100)" },
                values: new object[,] { { 1, "O'Brien" }, { 2, "Second" } });
            migrationBuilder.RenameColumn("Name", "MIGRATED_TEST_PROVIDER", "Label", "PUB");
            migrationBuilder.CreateIndex("IX_MIGRATED_TEST_PROVIDER", "MIGRATED_TEST_PROVIDER", "Label", "PUB");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex("IX_MIGRATED_TEST_PROVIDER", "MIGRATED_TEST_PROVIDER", "PUB");
            migrationBuilder.DropTable("MIGRATED_TEST_PROVIDER", "PUB");
            migrationBuilder.DropSequence("EF_TEST_SEQUENCE", "PUB");
        }
    }
}
