using System;
using System.Data.Common;
using System.Linq.Expressions;
using System.Threading.Tasks;
using EFCore.OpenEdge.SpecificationTests.TestUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestUtilities;

namespace EFCore.OpenEdge.SpecificationTests.Fixtures;

/// <summary>Uses EF Core's function model, context and seed data on the OpenEdge test store.</summary>
public sealed class OpenEdgeUdfDbFunctionFixture : UdfDbFunctionTestBase<OpenEdgeUdfDbFunctionFixture>.UdfFixtureBase
{
    protected override string StoreName => nameof(OpenEdgeUdfDbFunctionFixture);

    protected override ITestStoreFactory TestStoreFactory => OpenEdgeTestStoreFactory.Instance;

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);
        foreach (IMutableDbFunction function in modelBuilder.Model.GetDbFunctions())
        {
            // Bind the EF function contracts to this database's identifiers and owner.
            if (function.MethodInfo?.Name is "MyCustomLengthStatic" or "MyCustomLengthInstance")
            {
                IRelationalTypeMappingSource mappings = context.GetService<IRelationalTypeMappingSource>();
                RelationalTypeMapping integer = mappings.GetMapping(typeof(int));
                RelationalTypeMapping longInteger = mappings.GetMapping(typeof(long));
                function.Translation = arguments => new SqlUnaryExpression(
                    ExpressionType.Convert,
                    new SqlFunctionExpression("LENGTH", arguments, true, [true], typeof(int), integer),
                    typeof(long),
                    longInteger);
            }
            else if (function.Name == "IsDate")
            {
                function.IsBuiltIn = false;
                function.Schema = modelBuilder.Model.GetDefaultSchema();
            }
            else if (function.Name == "GetCustomerWithMostOrdersAfterDate")
            {
                function.Name = "MostOrdersAfter";
            }
            else if (function.Name == "IdentityString")
            {
                function.Schema = modelBuilder.Model.GetDefaultSchema();
            }
            else if (function.Name is "GetCustomerOrderCountByYear" or "GetOrdersWithMultipleProducts")
            {
                modelBuilder.HasDbFunction(function.MethodInfo!).HasOpenEdgeViewFilters("CustomerId");
            }
            else if (function.Name == "GetTopSellingProductsForCustomer")
            {
                modelBuilder.HasDbFunction(function.MethodInfo!)
                    .HasName("TopProductsByCustomer")
                    .HasOpenEdgeViewFilters("CustomerId");
            }
            else if (function.Name == "GetCustomerOrderCountByYearOnlyFrom2000")
            {
                modelBuilder.HasDbFunction(function.MethodInfo!)
                    .HasName("CustomerReportByYear")
                    .HasOpenEdgeViewFilters("CustomerId", "OnlyFrom2000");
            }
        }
    }

    /// <inheritdoc />
    protected override async Task SeedAsync(DbContext context)
    {
        // UdfFixtureBase tracks the sample graph and leaves the write to each provider.
        await base.SeedAsync(context);
        await context.SaveChangesAsync();

        string? owner = context.Model.GetDefaultSchema();
        if (owner == null || !owner.StartsWith("EFSPEC_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Database functions require an isolated test schema.");
        }

        await context.Database.OpenConnectionAsync();
        try
        {
            await using DbCommand command = context.Database.GetDbConnection().CreateCommand();
            foreach (string definition in OpenEdgeUdfDefinitions.Create(owner))
            {
                command.CommandText = definition;
                await command.ExecuteNonQueryAsync();
            }
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }
}
