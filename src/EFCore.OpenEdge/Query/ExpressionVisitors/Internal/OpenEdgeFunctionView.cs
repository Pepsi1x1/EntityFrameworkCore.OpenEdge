#nullable enable

using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;

/// <summary>Translates explicitly mapped table function arguments into view predicates.</summary>
internal static class OpenEdgeFunctionView
{
    internal static void ApplyFilters(SelectExpression select, ISqlExpressionFactory sql)
    {
        if (select.Tables is not [TableValuedFunctionExpression { Arguments.Count: > 0, IsBuiltIn: false,
                StoreFunction: { } store } function])
        {
            return;
        }

        const string ANNOTATION = OpenEdgeDbFunctionBuilderExtensions.VIEW_FILTERS;
        string[]? columns = store.DbFunctions.Select(mapping => mapping[ANNOTATION]).OfType<string[]>().FirstOrDefault();
        if (columns == null)
        {
            return;
        }

        if (columns.Length != function.Arguments.Count
            || store.DbFunctions.Any(mapping => mapping[ANNOTATION] is not string[] names || !columns.SequenceEqual(names)))
        {
            throw new InvalidOperationException($"All mappings of '{function.Name}' must specify the same OpenEdge view filters.");
        }

        // Apply filters before EF composes joins. Correlated arguments can then
        // become join conditions instead of requiring a lateral function call.
        ReplacingExpressionVisitor.Replace(function, function.Update([]), select);
        for (int index = 0; index < columns.Length; index++)
        {
            if (function.Arguments[index] is not SqlExpression argument)
            {
                throw new NotSupportedException("OpenEdge view filters require scalar SQL arguments.");
            }

            ColumnExpression column = new ColumnExpression(
                columns[index], function.Alias, argument.Type, argument.TypeMapping, nullable: true);
            select.ApplyPredicate(sql.Equal(column, argument));
        }
    }
}
