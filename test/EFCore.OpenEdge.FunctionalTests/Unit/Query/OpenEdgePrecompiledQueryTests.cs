using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Linq.Expressions;
using EFCore.OpenEdge.FunctionalTests.Shared;
using EFCore.OpenEdge.FunctionalTests.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Query
{
    /// <summary>Exercises EF query precompilation without opening a database connection.</summary>
    public sealed class OpenEdgePrecompiledQueryTests
    {
        /// <summary>Generated tracking queries must resolve keys from the runtime model.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        [Experimental("EF9100")]
        public void PrecompiledTrackingQueriesLiftEntityKeys(bool async)
        {
            DbContextOptions<ECommerceTestContext> options = new DbContextOptionsBuilder<ECommerceTestContext>()
                .UseOpenEdge("DSN=PrecompilationTests", "PUB")
                .Options;
            using ECommerceTestContext context = new ECommerceTestContext(options);
            IQueryCompilationContextFactory factory = context.GetService<IQueryCompilationContextFactory>();
            QueryCompilationContext runtime = factory.Create(async);
            QueryCompilationContext precompiled = factory.CreatePrecompiled(async);

            Assert.False(runtime.IsPrecompiling);
            Assert.True(precompiled.IsPrecompiling);
            Assert.Equal(async, precompiled.IsAsync);

            IQueryable<Customer> query = context.Customers.AsTracking().Where(customer => customer.Id > 0);
            LambdaExpression executor = async
                ? precompiled.CreateQueryExecutorExpression<IAsyncEnumerable<Customer>>(query.Expression)
                : precompiled.CreateQueryExecutorExpression<IEnumerable<Customer>>(query.Expression);

            EntityKeyVisitor visitor = new EntityKeyVisitor();
            visitor.Visit(executor);

            Assert.True(visitor.HasLiftedKey);
            Assert.False(visitor.HasEmbeddedKey);
        }

        [Experimental("EF9100")]
        private sealed class EntityKeyVisitor : ExpressionVisitor
        {
            internal bool HasLiftedKey { get; private set; }

            internal bool HasEmbeddedKey { get; private set; }

            protected override Expression VisitExtension(Expression node)
            {
                if (node is LiftableConstantExpression lifted)
                {
                    this.HasLiftedKey |= lifted.OriginalExpression.Value is IKey;
                    return node;
                }

                return base.VisitExtension(node);
            }

            protected override Expression VisitConstant(ConstantExpression node)
            {
                this.HasEmbeddedKey |= node.Value is IKey;
                return node;
            }
        }
    }
}
