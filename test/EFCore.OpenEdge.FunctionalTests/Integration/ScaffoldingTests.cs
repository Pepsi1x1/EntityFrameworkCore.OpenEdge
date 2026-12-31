using System.Data;
using System.Data.Odbc;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Unit.Scaffolding;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Integration
{
    /// <summary>
    /// Verifies the provider's design-time services against the SQL-created e-commerce schema.
    /// </summary>
    public sealed class ScaffoldingTests : ECommerceTestBase
    {
        /// <summary>
        /// Table selections must include all columns in catalog order and the selected relationships only.
        /// </summary>
        [Fact]
        public void ScaffoldTablesPreservesFacetsAndForeignKeys()
        {
            using ServiceProvider services = OpenEdgeDesignServiceProvider.Create();
            IDatabaseModelFactory factory = services.GetRequiredService<IDatabaseModelFactory>();
            DatabaseModelFactoryOptions options = new DatabaseModelFactoryOptions(
                tables: ["pub.customers_test_provider", "orders_test_provider"]);

            using OdbcConnection connection = new OdbcConnection(base.ConnectionString);
            connection.Open();
            DatabaseModel model = factory.Create(connection, options);

            Assert.Equal(ConnectionState.Open, connection.State);
            Assert.Equal(connection.Database, model.DatabaseName);
            Assert.Equal("PUB", model.DefaultSchema);
            Assert.Collection(model.Tables,
                table => Assert.Equal("CUSTOMERS_TEST_PROVIDER", table.Name),
                table => Assert.Equal("ORDERS_TEST_PROVIDER", table.Name));

            DatabaseTable customers = model.Tables[0];
            DatabaseTable orders = model.Tables[1];
            Assert.Same(model, orders.Database);
            Assert.Equal("PUB", orders.Schema);
            string[] expectedColumns = ["ID", "CUSTOMERID", "ORDERDATE", "TOTALAMOUNT", "STATUS"];
            Assert.Equal(expectedColumns, orders.Columns.Select(column => column.Name));
            Assert.Equal("date", orders.Columns[2].StoreType);
            Assert.Equal("decimal(10,2)", orders.Columns[3].StoreType);
            Assert.False(orders.Columns[3].IsNullable);
            Assert.Equal("character(50)", orders.Columns[4].StoreType);
            Assert.True(orders.Columns[4].IsNullable);
            Assert.Equal("bit", customers.Columns[^1].StoreType);

            DatabaseColumn primaryKey = Assert.Single(orders.PrimaryKey.Columns);
            Assert.Same(orders.Columns[0], primaryKey);
            Assert.Null(primaryKey.ValueGenerated);
            DatabaseForeignKey relationship = Assert.Single(orders.ForeignKeys);
            Assert.Same(customers, relationship.PrincipalTable);
            Assert.Same(orders.Columns[1], Assert.Single(relationship.Columns));
            Assert.Same(customers.Columns[0], Assert.Single(relationship.PrincipalColumns));
            Assert.Equal(ReferentialAction.NoAction, relationship.OnDelete);
            DatabaseIndex index = Assert.Single(orders.Indexes);
            Assert.False(index.IsUnique);
            Assert.Equal(relationship.Columns, index.Columns);
        }

        /// <summary>
        /// An excluded principal must not leave a dangling relationship on the selected table.
        /// </summary>
        [Fact]
        public void ScaffoldSingleTableExcludesOtherSchemasAndUnselectedPrincipals()
        {
            using ServiceProvider services = OpenEdgeDesignServiceProvider.Create();
            IDatabaseModelFactory factory = services.GetRequiredService<IDatabaseModelFactory>();
            DatabaseModelFactoryOptions options = new DatabaseModelFactoryOptions(
                tables: ["\"PUB\".\"ORDERS_TEST_PROVIDER\"", "other.customers_test_provider"],
                schemas: ["not_an_openedge_schema"]);

            using OdbcConnection connection = new OdbcConnection(base.ConnectionString);
            DatabaseModel model = factory.Create(connection, options);

            Assert.Equal(ConnectionState.Closed, connection.State);
            DatabaseTable table = Assert.Single(model.Tables);
            Assert.Equal("ORDERS_TEST_PROVIDER", table.Name);
            Assert.Empty(table.ForeignKeys);
        }

        /// <summary>
        /// Selecting a schema includes its user tables in addition to any explicit table names.
        /// </summary>
        [Fact]
        public void SchemaSelectionIncludesAllUserTablesButExcludesSystemCatalogs()
        {
            using ServiceProvider services = OpenEdgeDesignServiceProvider.Create();
            IDatabaseModelFactory factory = services.GetRequiredService<IDatabaseModelFactory>();
            DatabaseModelFactoryOptions options = new DatabaseModelFactoryOptions(
                tables: ["orders_test_provider"], schemas: ["pub"]);

            DatabaseModel model = factory.Create(base.ConnectionString, options);

            Assert.All(model.Tables, table => Assert.Equal("PUB", table.Schema));
            Assert.DoesNotContain(model.Tables, table => table.Name == "_File");
            DatabaseTable items = Assert.Single(model.Tables, table => table.Name == "ORDER_ITEMS_TEST_PROVIDER");
            Assert.Contains(items.ForeignKeys, key => key.PrincipalTable.Name == "ORDERS_TEST_PROVIDER");
            Assert.Contains(items.ForeignKeys, key => key.PrincipalTable.Name == "PRODUCTS_TEST_PROVIDER");
        }
    }
}
