#nullable enable

using System;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Microsoft.EntityFrameworkCore;

/// <summary>Configures table-valued function mappings backed by OpenEdge views.</summary>
public static class OpenEdgeDbFunctionBuilderExtensions
{
    internal const string VIEW_FILTERS = "OpenEdge:ViewFilters";

    /// <summary>
    /// Maps each function argument to an equality filter on the named view column.
    /// The view must have the function's mapped name and schema, and expose both the
    /// result columns and the filter columns.
    /// </summary>
    /// <param name="builder">A parameterized, user-defined table-valued function.</param>
    /// <param name="columns">View column names in function parameter order.</param>
    /// <returns>The configured function builder.</returns>
    public static DbFunctionBuilder HasOpenEdgeViewFilters(this DbFunctionBuilder builder, params string[] columns)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(columns);
        if (builder.Metadata.IsScalar || builder.Metadata.IsBuiltIn || builder.Metadata.Parameters.Count == 0)
        {
            throw new InvalidOperationException("OpenEdge view filters require a parameterized user-defined table function.");
        }

        if (columns.Length != builder.Metadata.Parameters.Count || Array.Exists(columns, string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Specify one view column name for each function parameter.", nameof(columns));
        }

        return builder.HasAnnotation(VIEW_FILTERS, (string[])columns.Clone());
    }
}
