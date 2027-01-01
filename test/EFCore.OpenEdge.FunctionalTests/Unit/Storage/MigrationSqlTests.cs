using System;
using EFCore.OpenEdge.FunctionalTests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Storage
{
    /// <summary>Checks exported SQL without opening a connection.</summary>
    public sealed class MigrationSqlTests
    {
        /// <summary>Checks statement boundaries, seed escaping and OpenEdge implicit transactions.</summary>
        [Fact]
        public void ScriptUsesOpenEdgeTransactions()
        {
            using MigrationContext context = CreateContext();
            IMigrator migrator = context.GetService<IMigrator>();
            string script = migrator.GenerateScript(Migration.InitialDatabase, UpgradeOpenEdgeMigration.ID);
            Assert.Contains("CREATE TABLE", script);
            Assert.Contains("O''Brien", script);
            Assert.Contains("SET CURRVAL 28", script);
            Assert.Contains("SET PRO_SQL_WIDTH 150", script);
            Assert.Contains("COMMIT", script);
            Assert.DoesNotContain("START TRANSACTION", script);
            Assert.DoesNotContain("BEGIN TRANSACTION", script);
            Assert.Contains(";", script);
        }

        /// <summary>Prevents generating a partial conditional script.</summary>
        [Fact]
        public void ConditionalDdlRequiresRuntimeMigrations()
        {
            using MigrationContext context = CreateContext();
            IMigrator migrator = context.GetService<IMigrator>();
            Assert.Throws<NotSupportedException>(() => migrator.GenerateScript(
                Migration.InitialDatabase, InitialOpenEdgeMigration.ID, MigrationsSqlGenerationOptions.Idempotent));
        }

        /// <summary>Comments are separate DDL statements and use SQL literal escaping even across line breaks.</summary>
        [Fact]
        public void CreatesAndClearsDescriptions()
        {
            using MigrationContext context = CreateContext();
            IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
            MigrationBuilder migration = new MigrationBuilder(context.Database.ProviderName);
            migration.CreateTable(
                name: "Items", schema: "PUB", comment: "Owner's list",
                columns: table => new { Id = table.Column<int>(comment: "First\r\nSecond") });
            migration.AlterTable("Items", schema: "PUB", oldComment: "Owner's list");
            migration.AlterColumn<int>("Id", "Items", schema: "PUB", oldClrType: typeof(int), oldComment: "First\r\nSecond");

            Assert.Collection(generator.Generate(migration.Operations),
                command => Assert.StartsWith("CREATE TABLE \"PUB\".\"Items\"", command.CommandText),
                command => Assert.Equal("ALTER TABLE \"PUB\".\"Items\" SET PRO_DESCRIPTION 'Owner''s list'", command.CommandText),
                command => Assert.Equal("ALTER TABLE \"PUB\".\"Items\" ALTER COLUMN \"Id\" SET PRO_DESCRIPTION 'First\r\nSecond'", command.CommandText),
                command => Assert.Equal("ALTER TABLE \"PUB\".\"Items\" SET PRO_DESCRIPTION ''", command.CommandText),
                command => Assert.Equal("ALTER TABLE \"PUB\".\"Items\" ALTER COLUMN \"Id\" SET PRO_DESCRIPTION ''", command.CommandText));
        }

        /// <summary>Native index renames preserve the default index and do not need a target model.</summary>
        [Fact]
        public void RenamesIndexInPlace()
        {
            using MigrationContext context = CreateContext();
            IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
            MigrationBuilder migration = new MigrationBuilder(context.Database.ProviderName);
            migration.RenameIndex("OldIndex", "NewIndex", table: "Items", schema: "PUB");

            MigrationCommand command = Assert.Single(generator.Generate(migration.Operations));
            Assert.Equal("ALTER TABLE \"PUB\".\"Items\" RENAME INDEX \"OldIndex\" TO \"NewIndex\"", command.CommandText);
        }

        /// <summary>INTEGER can grow to BIGINT in place while narrowing needs explicit data migration.</summary>
        [Fact]
        public void WidensIntegerInPlace()
        {
            using MigrationContext context = CreateContext();
            IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
            MigrationBuilder migration = new MigrationBuilder(context.Database.ProviderName);
            migration.AlterColumn<long>("Id", "Items", schema: "PUB", oldClrType: typeof(int));
            MigrationCommand command = Assert.Single(generator.Generate(migration.Operations));
            Assert.Equal("ALTER TABLE \"PUB\".\"Items\" ALTER COLUMN \"Id\" SET PRO_DATA_TYPE BIGINT", command.CommandText);

            MigrationBuilder reverse = new MigrationBuilder(context.Database.ProviderName);
            reverse.AlterColumn<int>("Id", "Items", schema: "PUB", oldClrType: typeof(long));
            Assert.Throws<NotSupportedException>(() => generator.Generate(reverse.Operations));
        }

        /// <summary>Rejects destructive conversions and bounds that cannot produce the requested first value.</summary>
        [Fact]
        public void RejectsUnsafeSchemaChanges()
        {
            using MigrationContext context = CreateContext();
            IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
            AlterColumnOperation change = new AlterColumnOperation
            {
                Name = "Label", Table = "Items", ColumnType = "varchar(30)", ClrType = typeof(string),
                OldColumn = new AddColumnOperation { ColumnType = "varchar(100)", ClrType = typeof(string) }
            };
            Assert.Throws<NotSupportedException>(() => generator.Generate([change]));
            CreateSequenceOperation sequence = new CreateSequenceOperation
            {
                Name = "Ids", MinValue = 1, StartValue = 1, IncrementBy = 1
            };
            Assert.Throws<ArgumentOutOfRangeException>(() => generator.Generate([sequence]));
        }

        /// <summary>An explicit unbounded length uses the largest OpenEdge character object.</summary>
        [Fact]
        public void UnboundedStringUsesMaximumClobWidth()
        {
            using MigrationContext context = CreateContext();
            IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
            MigrationBuilder migration = new MigrationBuilder(context.Database.ProviderName);
            migration.AddColumn<string>("Notes", "Items", schema: "PUB", maxLength: -1, nullable: true);

            MigrationCommand command = Assert.Single(generator.Generate(migration.Operations));
            Assert.Equal("ALTER TABLE \"PUB\".\"Items\" ADD \"Notes\" clob(1073741823)" + Environment.NewLine, command.CommandText);
        }

        private static MigrationContext CreateContext()
        {
            DbContextOptions<MigrationContext> options = new DbContextOptionsBuilder<MigrationContext>()
                .UseOpenEdge("DSN=Offline")
                .Options;
            return new MigrationContext(options);
        }
    }
}
