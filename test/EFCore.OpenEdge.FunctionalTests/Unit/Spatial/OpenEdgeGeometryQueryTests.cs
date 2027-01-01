#nullable enable

using System;
using System.Linq;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.NetTopologySuite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NetTopologySuite.Geometries;
using Xunit;

namespace EFCore.OpenEdge.FunctionalTests.Unit.Spatial;

/// <summary>Checks projection nullability and the server boundary through EF's public query pipeline.</summary>
public sealed class OpenEdgeGeometryQueryTests
{
    /// <summary>Both operands of a nullable spatial calculation propagate null in the final projection.</summary>
    [Fact]
    public void NullableResultsPropagateMissingGeometry()
    {
        SelectorCapture capture = new SelectorCapture();
        using GeometryContext context = new GeometryContext(capture);
        IQueryable<Location> locations = context.Set<Location>();
        Point start = new Point(0, 0);
        Point end = new Point(3, 4);
        Func<Location, double?> distance = capture.CompileSelector(
            locations.Select(row => (double?)row.Start!.Distance(row.End!)));
        Func<Location, string> text = capture.CompileSelector(locations.Select(row => row.Start!.AsText()));

        Assert.Null(distance(new Location { Start = start }));
        Assert.Null(distance(new Location { End = end }));
        Assert.Equal(5d, distance(new Location { Start = start, End = end }));
        Assert.Null(text(new Location()));
        Assert.Equal(start.AsText(), text(new Location { Start = start }));
    }

    /// <summary>A non-nullable CLR calculation must not silently default when its receiver is null.</summary>
    [Fact]
    public void NonNullableCalculationRetainsClrBehavior()
    {
        SelectorCapture capture = new SelectorCapture();
        using GeometryContext context = new GeometryContext(capture);
        IQueryable<Location> locations = context.Set<Location>();
        Func<Location, double> distance = capture.CompileSelector(
            locations.Select(row => row.Start!.Distance(row.End!)));

        Assert.Throws<NullReferenceException>(() => distance(new Location { End = new Point(3, 4) }));
    }

    /// <summary>A missing spatial operand cannot satisfy a conditional geometry projection.</summary>
    [Fact]
    public void MissingGeometryDoesNotSatisfyAComparison()
    {
        SelectorCapture capture = new SelectorCapture();
        using GeometryContext context = new GeometryContext(capture);
        IQueryable<Location> locations = context.Set<Location>();
        Func<Location, Point?> select = capture.CompileSelector(
            locations.Select(row => row.Start!.NumPoints > 0 ? row.Start : row.End));
        Point fallback = new Point(1, 1);
        Point start = new Point(0, 0);

        Assert.Same(fallback, select(new Location { End = fallback }));
        Assert.Same(start, select(new Location { Start = start, End = fallback }));
    }

    /// <summary>Spatial argument null handling must preserve the scalar aggregate on the server.</summary>
    [Fact]
    public void GeometryIndexKeepsTheAggregateInSql()
    {
        SelectorCapture capture = new SelectorCapture();
        using GeometryContext context = new GeometryContext(capture);
        IQueryable<Location> locations = context.Set<Location>();
        IQueryable<Location> candidates = locations.Where(item => item.Id < 0);

        string sql = locations.Select(row => row.Start!.GetGeometryN(candidates.Min(item => item.Id))).ToQueryString();

        Assert.Contains("MIN(", sql);
        Assert.Contains("WHERE", sql);
    }

    /// <summary>Only null propagation is reducible to SQL. A spatial filter must still require a translator.</summary>
    [Fact]
    public void NullablePredicatesUseServerNullChecksOnly()
    {
        SelectorCapture capture = new SelectorCapture();
        using GeometryContext context = new GeometryContext(capture);
        IQueryable<Location> locations = context.Set<Location>();

        // Build the lifted comparison directly. In ordinary C# the method always returns bool.
        Expression<Func<Location, bool?>> lifted = row => row.Start!.Intersects(row.End!);
        ConstantExpression absent = Expression.Constant(null, typeof(bool?));
        BinaryExpression comparison = Expression.Equal(lifted.Body, absent);
        Expression<Func<Location, bool>> predicate = Expression.Lambda<Func<Location, bool>>(comparison, lifted.Parameters);
        string sql = locations.Where(predicate).ToQueryString();

        Assert.Contains("\"Start\" IS NULL", sql);
        Assert.Contains("\"End\" IS NULL", sql);
        Assert.Contains(" OR ", sql);
        Assert.Throws<InvalidOperationException>(() => locations.Where(row => row.Start!.Intersects(row.End!)).ToQueryString());
    }

    private sealed class Location
    {
        public int Id { get; set; }
        public Point? Start { get; set; }
        public Point? End { get; set; }
    }

    private sealed class GeometryContext(SelectorCapture capture) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseOpenEdge("DSN=GeometryQuery").UseOpenEdgeNetTopologySuite().AddInterceptors(capture);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Location>().Property(row => row.Start).HasColumnType("varbinary(256)");
            modelBuilder.Entity<Location>().Property(row => row.End).HasMaxLength(256);
        }
    }

    // Application interceptors run after provider interceptors, so the selector here is the
    // expression EF receives for compilation. This lets the tests exercise it without a broker.
    private sealed class SelectorCapture : IQueryExpressionInterceptor
    {
        private LambdaExpression? _selector;

        /// <inheritdoc />
        public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData)
        {
            if (queryExpression is MethodCallExpression
                {
                    Method.Name: nameof(Queryable.Select),
                    Arguments: [_, UnaryExpression { Operand: LambdaExpression selector }]
                })
            {
                this._selector = selector;
            }

            return queryExpression;
        }

        internal Func<Location, TResult> CompileSelector<TResult>(IQueryable<TResult> query)
        {
            this._selector = null;
            _ = query.ToQueryString();
            Expression<Func<Location, TResult>> selector = Assert.IsAssignableFrom<Expression<Func<Location, TResult>>>(this._selector);
            return selector.Compile();
        }
    }
}
