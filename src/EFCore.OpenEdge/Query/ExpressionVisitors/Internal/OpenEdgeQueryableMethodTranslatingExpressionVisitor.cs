#nullable enable

using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Turns structural JSON collections into a query over their zero-based positions.</summary>
internal sealed class OpenEdgeQueryableMethodTranslatingExpressionVisitor : RelationalQueryableMethodTranslatingExpressionVisitor
{
    internal OpenEdgeQueryableMethodTranslatingExpressionVisitor(
        QueryableMethodTranslatingExpressionVisitorDependencies dependencies,
        RelationalQueryableMethodTranslatingExpressionVisitorDependencies relationalDependencies,
        RelationalQueryCompilationContext context)
        : base(dependencies, relationalDependencies, context)
    {
    }

    private OpenEdgeQueryableMethodTranslatingExpressionVisitor(OpenEdgeQueryableMethodTranslatingExpressionVisitor parent)
        : base(parent)
    {
    }

    protected override QueryableMethodTranslatingExpressionVisitor CreateSubqueryVisitor()
        => new OpenEdgeQueryableMethodTranslatingExpressionVisitor(this);

    protected override bool IsNaturallyOrdered(SelectExpression selectExpression)
    {
        // The ordinal added by EF carries the original array order. Any other
        // ordering, including the reverse order, is meaningful to the caller.
        return base.IsNaturallyOrdered(selectExpression)
            || selectExpression is
            {
                Tables: [FromSqlExpression positions],
                Orderings: [{ IsAscending: true, Expression: ColumnExpression column }]
            }
            && positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION)?.Value is string ordinal
            && column.TableAlias == positions.Alias && column.Name == ordinal && column.Type == typeof(int);
    }

    protected override ShapedQueryExpression? TransformJsonQueryToTable(JsonQueryExpression jsonQueryExpression)
    {
        if (!jsonQueryExpression.IsCollection || !OpenEdgeJsonScalar.IsBounded(jsonQueryExpression.JsonColumn))
        {
            return base.TransformJsonQueryToTable(jsonQueryExpression);
        }

        // The inline collection gives EF a unique table alias, an integer identifier
        // and its natural ordering. Substitute a full ordinal source before composition.
        InlineQueryRootExpression seed = new InlineQueryRootExpression([Expression.Constant(0)], typeof(int));
        if (base.TranslateInlineQueryRoot(seed) is not { QueryExpression: SelectExpression
            { Tables: [ValuesExpression values], Orderings: [{ Expression: ColumnExpression ordinal }] } select } query)
        {
            return base.TransformJsonQueryToTable(jsonQueryExpression);
        }

        FromSqlExpression positions = OpenEdgeJsonOrdinals.Create(values.Alias, ordinal.Name);
        ReplacingExpressionVisitor.Replace(values, positions, select);
        ISqlExpressionFactory sql = base.RelationalDependencies.SqlExpressionFactory;
        SqlExpression length = OpenEdgeJsonScalar.ArrayLength(
            jsonQueryExpression, sql, base.RelationalDependencies.TypeMappingSource);
        select.ApplyPredicate(sql.LessThan(ordinal, length));

        // Retain the JSON owner key and every path segment. EF can then bind scalar
        // member access and materialize the complete element with its own JSON reader.
        JsonQueryExpression element = jsonQueryExpression.BindCollectionElement(ordinal);
        ProjectionMember member = new ProjectionMember();
        select.ReplaceProjection(new Dictionary<ProjectionMember, Expression> { [member] = element });
        ProjectionBindingExpression binding = new ProjectionBindingExpression(select, member, typeof(ValueBuffer));
        RelationalStructuralTypeShaperExpression shaper = new RelationalStructuralTypeShaperExpression(
            element.StructuralType, binding, nullable: false);
        return query.UpdateShaperExpression(shaper);
    }
}
