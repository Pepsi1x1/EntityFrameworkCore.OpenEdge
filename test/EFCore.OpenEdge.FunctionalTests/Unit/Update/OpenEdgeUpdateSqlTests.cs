using System.Collections.Generic;
using EFCore.OpenEdge.FunctionalTests.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Update;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Update
{
    /// <summary>Verifies SQL generated outside the tracked SaveChanges pipeline.</summary>
    public sealed class OpenEdgeUpdateSqlTests
    {
        /// <summary>Migration commands have no parameter collection and require escaped literals.</summary>
        [Fact]
        public void MigrationDataOperationsEmitEscapedLiterals()
        {
            using ECommerceTestContext context = CreateContext();
            IMigrationsSqlGenerator generator = context.GetService<IMigrationsSqlGenerator>();
            InsertDataOperation insert = new InsertDataOperation
            {
                Table = "Customers",
                Schema = "PUB",
                Columns = ["Id", "Name"],
                ColumnTypes = ["integer", "varchar"],
                Values = new object[,] { { 42, "O'Neil" } }
            };
            UpdateDataOperation update = new UpdateDataOperation
            {
                Table = "Customers",
                Schema = "PUB",
                KeyColumns = ["Id"],
                KeyColumnTypes = ["integer"],
                KeyValues = new object[,] { { 42 } },
                Columns = ["Name"],
                ColumnTypes = ["varchar"],
                Values = new object[,] { { "D'Angelo" } }
            };
            DeleteDataOperation delete = new DeleteDataOperation
            {
                Table = "Customers",
                Schema = "PUB",
                KeyColumns = ["Id"],
                KeyColumnTypes = ["integer"],
                KeyValues = new object[,] { { 42 } }
            };

            IReadOnlyList<MigrationCommand> statements = generator.Generate([insert, update, delete]);

            Assert.Equal(3, statements.Count);
            Assert.Contains("42, 'O''Neil'", statements[0].CommandText);
            Assert.Contains("\"Name\" = 'D''Angelo'", statements[1].CommandText);
            Assert.Contains("WHERE \"Id\" = 42", statements[1].CommandText);
            Assert.Contains("WHERE \"Id\" = 42", statements[2].CommandText);
            Assert.All(statements, statement =>
            {
                Assert.DoesNotContain("RETURNING", statement.CommandText);
                Assert.DoesNotContain("?", statement.CommandText);
            });
        }

        /// <summary>OpenEdge requires a source table when selecting the next sequence value.</summary>
        [Fact]
        public void StandaloneSequenceReadUsesSingleRowSource()
        {
            using ECommerceTestContext context = CreateContext();
            IUpdateSqlGenerator generator = context.GetService<IUpdateSqlGenerator>();
            string sql = generator.GenerateNextSequenceValueOperation("CustomerSequence", "PUB");
            Assert.Equal("SELECT \"PUB\".\"CustomerSequence\".NEXTVAL FROM SYSPROGRESS.SYSCALCTABLE", sql);
        }

        private static ECommerceTestContext CreateContext()
        {
            DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
                .UseOpenEdge("DSN=UpdateSqlTests", "PUB")
                .Options;
            return new ECommerceTestContext(options);
        }
    }
}
