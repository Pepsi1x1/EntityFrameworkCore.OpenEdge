#nullable enable

using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal
{
    /// <summary>Shortens generated column aliases and their references as a single operation.</summary>
    internal sealed class OpenEdgeProjectionAliases : ExpressionVisitor
    {
        private readonly HashSet<string> _reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _longNames = new List<string>();
        private readonly Dictionary<string, string> _aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> _derivedTables = new HashSet<string>();

        internal void Register(SelectExpression select)
        {
            foreach (ProjectionExpression projection in select.Projection)
            {
                if (projection.Alias.Length <= OpenEdgeIdentifier.MAX_LENGTH)
                {
                    this._reserved.Add(projection.Alias);
                }
                else
                {
                    this._longNames.Add(projection.Alias);
                }
            }
        }

        internal Expression Rewrite(Expression query)
        {
            // EF may add a numeric suffix to an already full-length column name.
            // Keep short names intact and use the same alias throughout a set operation.
            foreach (string name in this._longNames)
            {
                if (!this._aliases.ContainsKey(name))
                {
                    this._aliases.Add(name, OpenEdgeIdentifier.ReserveName(name, this._reserved, OpenEdgeIdentifier.MAX_LENGTH));
                }
            }

            return this.Visit(query);
        }

        protected override Expression VisitExtension(Expression node)
        {
            if (node is ShapedQueryExpression shaped)
            {
                return shaped.Update(this.Visit(shaped.QueryExpression), shaped.ShaperExpression);
            }

            if (node is SelectExpression select)
            {
                foreach (TableExpressionBase source in select.Tables)
                {
                    TableExpressionBase table = source is JoinExpressionBase join ? join.Table : source;
                    if (table is SelectExpression or SetOperationBase && table.Alias != null)
                    {
                        this._derivedTables.Add(table.Alias);
                    }
                }
            }

            if (node is ProjectionExpression projection && this._aliases.TryGetValue(projection.Alias, out string? alias))
            {
                return new ProjectionExpression((SqlExpression)this.Visit(projection.Expression), alias);
            }

            if (node is ColumnExpression column && this._derivedTables.Contains(column.TableAlias)
                && this._aliases.TryGetValue(column.Name, out string? name))
            {
                return new ColumnExpression(name, column.TableAlias, column.Column, column.Type, column.TypeMapping, column.IsNullable);
            }

            return base.VisitExtension(node);
        }
    }
}
