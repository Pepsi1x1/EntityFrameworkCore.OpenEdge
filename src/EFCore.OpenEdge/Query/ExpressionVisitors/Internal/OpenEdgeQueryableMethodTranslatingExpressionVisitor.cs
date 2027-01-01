#nullable enable

using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Turns bounded JSON collections into a query over their zero-based positions.</summary>
internal sealed class OpenEdgeQueryableMethodTranslatingExpressionVisitor : RelationalQueryableMethodTranslatingExpressionVisitor
{
    private readonly bool _isSubquery;
    private bool _translatingUpdate;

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
        this._isSubquery = true;
    }

    protected override QueryableMethodTranslatingExpressionVisitor CreateSubqueryVisitor()
        => new OpenEdgeQueryableMethodTranslatingExpressionVisitor(this);

    public override Expression Translate(Expression expression)
    {
        Expression result = base.Translate(expression);
        if (!this._isSubquery && base.QueryCompilationContext.QueryTrackingBehavior == QueryTrackingBehavior.NoTrackingWithIdentityResolution
            && result is ShapedQueryExpression shaped)
        {
            OpenEdgeJsonIdentity.Validate(shaped.ShaperExpression);
        }

        return result;
    }

    protected override UpdateExpression TranslateExecuteUpdate(ShapedQueryExpression source, IReadOnlyList<ExecuteUpdateSetter> setters)
    {
        bool previous = this._translatingUpdate;
        this._translatingUpdate = true;
        try
        {
            return base.TranslateExecuteUpdate(source, setters);
        }
        finally
        {
            this._translatingUpdate = previous;
        }
    }

    protected override Expression VisitMethodCall(MethodCallExpression methodCallExpression)
    {
        // EF visits a primitive indexer again when binding a SetProperty target.
        // Retain the array column and index until it builds the partial setter.
        if (this._translatingUpdate && OpenEdgePrimitiveUpdate.Bind(methodCallExpression, item => base.TranslateExpression(item)) is { } target)
        {
            return target;
        }

        return base.VisitMethodCall(methodCallExpression);
    }

    protected override SqlExpression? GenerateJsonPartialUpdateSetter(
        Expression target, SqlExpression value, ref SqlExpression? existingSetterValue)
    {
        if (existingSetterValue == null && OpenEdgePrimitiveUpdate.Rewrite(target, value, base.RelationalDependencies) is { } updated)
        {
            return updated;
        }

        if (OpenEdgeJsonUpdate.Create(target, value, existingSetterValue, base.RelationalDependencies) is not { } patch)
        {
            return base.GenerateJsonPartialUpdateSetter(target, value, ref existingSetterValue);
        }

        if (existingSetterValue == null)
        {
            return patch;
        }

        // EF emits a single assignment when a later setter updates the previous
        // expression in place. Each source value still reads the original row.
        existingSetterValue = patch;
        return null;
    }

    protected override Expression VisitExtension(Expression extensionExpression)
    {
        Expression translated = base.VisitExtension(extensionExpression);
        if (translated is ShapedQueryExpression { QueryExpression: SelectExpression select })
        {
            OpenEdgeFunctionView.ApplyFilters(select, base.RelationalDependencies.SqlExpressionFactory);
        }

        return translated;
    }

    protected override ShapedQueryExpression TranslateDistinct(ShapedQueryExpression source)
        => OpenEdgePrimitiveDistinct.TryApply(source, base.RelationalDependencies.SqlExpressionFactory)
            || OpenEdgeJsonDistinct.TryApply(source, base.RelationalDependencies.SqlExpressionFactory)
            ? source
            : base.TranslateDistinct(source);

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
        if (!jsonQueryExpression.IsCollection || !OpenEdgeJsonScalar.IsBounded(jsonQueryExpression.JsonColumn)
            || this.CreatePositions(jsonQueryExpression.JsonColumn, jsonQueryExpression.Path) is not { } rowset)
        {
            return base.TransformJsonQueryToTable(jsonQueryExpression);
        }

        (ShapedQueryExpression query, SelectExpression select, ColumnExpression ordinal) = rowset;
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

    protected override ShapedQueryExpression? TranslateContains(ShapedQueryExpression source, Expression item)
    {
        // OpenEdge rejects a correlated token lookup in an IN subquery's SELECT
        // list. Let EF translate equality in EXISTS, retaining null compensation.
        if (source.QueryExpression is SelectExpression
            {
                Tables: [FromSqlExpression positions], Limit: null, Offset: null, GroupBy.Count: 0, Having: null
            } && positions.FindAnnotation(OpenEdgeJsonOrdinals.POSITION) != null
            && source.ShaperExpression.Type == item.Type && OpenEdgePrimitiveCollection.SupportsElement(item.Type))
        {
            ParameterExpression element = Expression.Parameter(item.Type, "element");
            BinaryExpression equality = Expression.Equal(element, item);
            return base.TranslateAny(source, Expression.Lambda(equality, element));
        }

        return base.TranslateContains(source, item);
    }

    protected override ShapedQueryExpression? TranslateParameterQueryRoot(ParameterQueryRootExpression root)
    {
        ShapedQueryExpression? translated = base.TranslateParameterQueryRoot(root);
        if (translated != null)
        {
            return translated;
        }

        // ODBC cannot bind a table as one parameter. Keep the collection
        // parameterized through EF's per-element expansion and null handling.
        QueryParameterExpression parameter = root.QueryParameterExpression;
        QueryParameterExpression elements = new QueryParameterExpression(
            parameter.Name, parameter.Type, Microsoft.EntityFrameworkCore.ParameterTranslationMode.MultipleParameters);
        ParameterQueryRootExpression expanded = new ParameterQueryRootExpression(root.ElementType, elements);
        return base.TranslateParameterQueryRoot(expanded);
    }

    protected override ShapedQueryExpression? TranslatePrimitiveCollection(
        SqlExpression sqlExpression, IProperty? property, string tableAlias)
    {
        if (property?.GetElementType() is not { } element
            || sqlExpression.TypeMapping?.ElementTypeMapping is not RelationalTypeMapping mapping
            || OpenEdgePrimitiveCollection.Bind(sqlExpression) is not { } array
            || this.CreatePositions(array.Document, array.Path) is not { } rowset)
        {
            return base.TranslatePrimitiveCollection(sqlExpression, property, tableAlias);
        }

        (ShapedQueryExpression query, SelectExpression select, ColumnExpression ordinal) = rowset;
        JsonScalarExpression value = new JsonScalarExpression(
            array.Document, [.. array.Path, new PathSegment(ordinal)], mapping.ClrType, mapping, element.IsNullable);
        ProjectionMember member = new ProjectionMember();
        select.ReplaceProjection(new Dictionary<ProjectionMember, Expression> { [member] = value });
        Type result = element.ClrType;
        Type bindingType = result.IsValueType && Nullable.GetUnderlyingType(result) == null
            ? typeof(Nullable<>).MakeGenericType(result)
            : result;
        Expression binding = new ProjectionBindingExpression(select, member, bindingType);
        return query.UpdateShaperExpression(bindingType == result ? binding : Expression.Convert(binding, result));
    }

    private (ShapedQueryExpression Query, SelectExpression Select, ColumnExpression Position)? CreatePositions(
        ColumnExpression document, IReadOnlyList<PathSegment> path)
    {
        // The inline collection gives EF a unique table alias, an integer identifier
        // and its natural ordering. Substitute a full ordinal source before composition.
        InlineQueryRootExpression seed = new InlineQueryRootExpression([Expression.Constant(0)], typeof(int));
        if (base.TranslateInlineQueryRoot(seed) is not { QueryExpression: SelectExpression
            { Tables: [ValuesExpression values], Orderings: [{ Expression: ColumnExpression ordinal }] } select } query)
        {
            return null;
        }

        FromSqlExpression positions = OpenEdgeJsonOrdinals.Create(values.Alias, ordinal.Name);
        ReplacingExpressionVisitor.Replace(values, positions, select);
        ISqlExpressionFactory sql = base.RelationalDependencies.SqlExpressionFactory;
        SqlExpression length = OpenEdgeJsonScalar.ArrayLength(
            document, path, sql, base.RelationalDependencies.TypeMappingSource);
        select.ApplyPredicate(sql.LessThan(ordinal, length));

        return (query, select, ordinal);
    }
}
