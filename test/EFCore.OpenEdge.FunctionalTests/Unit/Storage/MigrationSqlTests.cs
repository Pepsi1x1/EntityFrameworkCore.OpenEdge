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

        private static MigrationContext CreateContext()
        {
            DbContextOptions<MigrationContext> options = new DbContextOptionsBuilder<MigrationContext>()
                .UseOpenEdge("DSN=Offline")
                .Options;
            return new MigrationContext(options);
        }
    }
}
