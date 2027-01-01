using System;
using System.Linq;
using EFCore.OpenEdge.FunctionalTests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Provides mapped functions for offline SQL generation tests.</summary>
    internal sealed class OpenEdgeFunctionContext(DbContextOptions<OpenEdgeFunctionContext> options) : DbContext(options)
    {
        /// <summary>Queries a parameterless function backed by a view.</summary>
        [DbFunction(Schema = "Sales")]
        public IQueryable<StorageRow> ActiveItems()
            => this.FromExpression(() => this.ActiveItems());

        /// <summary>Queries a parameterized function.</summary>
        [DbFunction(Schema = "Sales")]
        public IQueryable<StorageRow> ItemsByGroup(int groupId)
            => this.FromExpression(() => this.ItemsByGroup(groupId));

        /// <summary>Filters the view by a column outside its projected type.</summary>
        [DbFunction(Schema = "Sales")]
        public IQueryable<StorageRow> WarehouseItems(short warehouseId)
            => this.FromExpression(() => this.WarehouseItems(warehouseId));

        /// <summary>Filters a view by two differently typed arguments.</summary>
        [DbFunction(Schema = "Sales")]
        public IQueryable<StorageRow> Inventory(short warehouseId, string category)
            => this.FromExpression(() => this.Inventory(warehouseId, category));

        /// <summary>Computes the filter argument from an outer row.</summary>
        [DbFunction(Schema = "Sales")]
        public static short NextWarehouse(short warehouseId)
            => throw new NotSupportedException();

        /// <summary>Filters a view by a Boolean argument.</summary>
        [DbFunction(Schema = "Sales")]
        public IQueryable<StorageRow> AvailableItems(short warehouseId, bool active)
            => this.FromExpression(() => this.AvailableItems(warehouseId, active));

        /// <summary>Queries a parameterless built-in function.</summary>
        [DbFunction(IsBuiltIn = true)]
        public IQueryable<StorageRow> BuiltInRows()
            => this.FromExpression(() => this.BuiltInRows());

        /// <summary>Tests a membership predicate against a list of Boolean values.</summary>
        public static bool IsOrIsNotABC(string value)
            => throw new NotSupportedException();

        /// <inheritdoc />
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<StorageRow>().HasNoKey().ToFunction(nameof(ActiveItems));
            modelBuilder.HasDbFunction(typeof(OpenEdgeFunctionContext).GetMethod(nameof(WarehouseItems))!)
                .HasOpenEdgeViewFilters("WarehouseId");
            modelBuilder.HasDbFunction(typeof(OpenEdgeFunctionContext).GetMethod(nameof(AvailableItems))!)
                .HasOpenEdgeViewFilters("SmallInteger", "Active");
            modelBuilder.HasDbFunction(typeof(OpenEdgeFunctionContext).GetMethod(nameof(Inventory))!)
                .HasName("WarehouseInventory")
                .HasOpenEdgeViewFilters("WarehouseId", "Category");
            modelBuilder.HasDbFunction(typeof(OpenEdgeFunctionContext).GetMethod(nameof(IsOrIsNotABC))!)
                .HasTranslation(arguments =>
                {
                    SqlExpression item = arguments[0];
                    SqlExpression[] letters =
                    [
                        new SqlConstantExpression("A", item.TypeMapping),
                        new SqlConstantExpression("B", item.TypeMapping),
                        new SqlConstantExpression("C", item.TypeMapping)
                    ];
                    SqlExpression[] flags =
                    [
                        new SqlConstantExpression(true, null),
                        new SqlConstantExpression(false, null)
                    ];
                    return new InExpression(new InExpression(item, letters, null), flags, null);
                });
        }
    }
}
