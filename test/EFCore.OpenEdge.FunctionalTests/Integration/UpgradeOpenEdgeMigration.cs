using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EFCore.OpenEdge.FunctionalTests.Integration
{
    /// <summary>Applies changes to existing objects while retaining migrated data.</summary>
    [DbContext(typeof(MigrationContext))]
    [Migration(ID)]
    public sealed class UpgradeOpenEdgeMigration : Migration
    {
        internal const string ID = "20261231000002_UpgradeOpenEdge";
        private const string Table = "MIGRATED_TEST_PROVIDER";
        private const string Sequence = "EF_TEST_SEQUENCE";

        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
            modelBuilder.HasSequence<long>(Sequence, "PUB").StartsAt(5).IncrementsBy(3);
            modelBuilder.Entity("MigratedRow", entity =>
            {
                entity.ToTable(Table, "PUB");
                entity.Property<int>("Id").ValueGeneratedNever();
                entity.HasKey("Id");
                entity.Property<string>("Label").HasMaxLength(150);
                entity.HasIndex("Label").HasDatabaseName("IX_PROVIDER_LABEL");
            });
        }

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "IX_MIGRATED_TEST_PROVIDER", newName: "IX_PROVIDER_LABEL", table: Table, schema: "PUB");
            migrationBuilder.AlterColumn<string>(
                name: "Label", table: Table, schema: "PUB", maxLength: 150, nullable: true,
                oldClrType: typeof(string), oldMaxLength: 100);
            migrationBuilder.AlterSequence(Sequence, schema: "PUB", incrementBy: 3, oldIncrementBy: 2);
            migrationBuilder.RestartSequence(Sequence, startValue: 31, schema: "PUB");
            migrationBuilder.UpdateData(
                table: Table, schema: "PUB", keyColumn: "Id", keyValue: 1, column: "Label", value: new string('a', 130));
            migrationBuilder.DeleteData(table: Table, schema: "PUB", keyColumn: "Id", keyValue: 2);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex("IX_PROVIDER_LABEL", table: Table, schema: "PUB");
            migrationBuilder.CreateIndex("IX_MIGRATED_TEST_PROVIDER", Table, "Label", schema: "PUB");
            migrationBuilder.AlterSequence(Sequence, schema: "PUB", incrementBy: 2, oldIncrementBy: 3);
            migrationBuilder.UpdateData(
                table: Table, schema: "PUB", keyColumn: "Id", keyValue: 1, column: "Label", value: "O'Brien");
            migrationBuilder.InsertData(
                table: Table, schema: "PUB", columns: new[] { "Id", "Label" },
                columnTypes: new[] { "integer", "varchar(150)" }, values: new object[] { 2, "Second" });
            migrationBuilder.Sql("ALTER TABLE PUB.MIGRATED_TEST_PROVIDER ALTER COLUMN Label SET PRO_SQL_WIDTH 100");
            migrationBuilder.Sql("ALTER TABLE PUB.MIGRATED_TEST_PROVIDER ALTER COLUMN Label SET NOT NULL");
        }
    }
}
