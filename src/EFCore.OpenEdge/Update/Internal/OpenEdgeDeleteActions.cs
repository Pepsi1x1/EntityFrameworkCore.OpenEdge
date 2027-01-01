#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;

namespace EntityFrameworkCore.OpenEdge.Update.Internal;

/// <summary>Plans set-based changes for untracked dependents before a tracked DELETE.</summary>
internal sealed class OpenEdgeDeleteActions(
    ModificationCommandBatchFactoryDependencies dependencies,
    IReadOnlyList<IRelationalParameter> parameters)
{
    private readonly List<IRelationalCommand> _commands = [];
    private readonly HashSet<string> _path = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private ISqlGenerationHelper Sql => dependencies.SqlGenerationHelper;

    internal static IReadOnlyList<IRelationalCommand> Create(
        IReadOnlyModificationCommand command,
        ModificationCommandBatchFactoryDependencies dependencies,
        IReadOnlyList<IRelationalParameter> parameters)
    {
        IEnumerable<IForeignKey> references = command.Table == null
            ? command.Entries.SelectMany(entry => entry.EntityType.GetReferencingForeignKeys())
            : command.Table.ReferencingForeignKeyConstraints.SelectMany(constraint => constraint.MappedForeignKeys);
        if (!references.Any(foreignKey => foreignKey.GetOpenEdgeSaveChangesAction().HasValue))
        {
            return [];
        }

        if (command.StoreStoredProcedure != null || command.Table == null
            || dependencies.UpdateSqlGenerator is not OpenEdgeUpdateSqlGenerator generator)
        {
            throw new NotSupportedException("OpenEdge SaveChanges cascades require a tracked table DELETE.");
        }

        OpenEdgeDeleteActions actions = new OpenEdgeDeleteActions(dependencies, parameters);
        actions.Visit(command.Table, generator.GetDeletePredicate(command));
        return actions._commands;
    }

    private void Visit(ITable principal, string predicate)
    {
        this._path.Add(principal.Name);
        foreach (IForeignKeyConstraint constraint in principal.ReferencingForeignKeyConstraints)
        {
            DeleteBehavior? action = GetAction(constraint);
            if (!action.HasValue)
            {
                continue;
            }

            ITable dependent = constraint.Table;
            if (this._path.Contains(dependent.Name))
            {
                throw new NotSupportedException("OpenEdge SaveChanges cascades cannot revisit a table name on the same delete path.");
            }

            string filter = this.CreateFilter(constraint, predicate);
            string target = this.Sql.DelimitIdentifier(dependent.Name, dependent.Schema);
            if (action == DeleteBehavior.Cascade)
            {
                // Descendants must still be able to join through their parent row.
                this.Visit(dependent, filter);
                this.Add($"DELETE FROM {target} WHERE {filter}");
            }
            else
            {
                if (constraint.Columns.Any(column => !column.IsNullable))
                {
                    throw new InvalidOperationException($"OpenEdge cannot set required columns of '{constraint.Name}' to null.");
                }

                string assignments = string.Join(", ", constraint.Columns.Select(column => $"{this.Sql.DelimitIdentifier(column.Name)} = NULL"));
                this.Add($"UPDATE {target} SET {assignments} WHERE {filter}");
            }
        }

        this._path.Remove(principal.Name);
    }

    private static DeleteBehavior? GetAction(IForeignKeyConstraint constraint)
    {
        DeleteBehavior?[] actions = constraint.MappedForeignKeys.Select(key => key.GetOpenEdgeSaveChangesAction()).Distinct().ToArray();
        if (actions.Length > 1)
        {
            throw new NotSupportedException($"All mappings of '{constraint.Name}' must agree on the OpenEdge SaveChanges action.");
        }

        return actions.SingleOrDefault();
    }

    private string CreateFilter(IForeignKeyConstraint constraint, string predicate)
    {
        ITable parent = constraint.PrincipalTable;
        string source = this.Sql.DelimitIdentifier(parent.Name, parent.Schema);
        string principal = this.Sql.DelimitIdentifier(parent.Name);
        string dependent = this.Sql.DelimitIdentifier(constraint.Table.Name);
        IEnumerable<string> matches = constraint.PrincipalColumns.Zip(constraint.Columns, (key, column) =>
            $"{principal}.{this.Sql.DelimitIdentifier(key.Name)} = {dependent}.{this.Sql.DelimitIdentifier(column.Name)}");
        string join = string.Join(" AND ", matches);
        return $"EXISTS (SELECT 1 FROM {source} WHERE {join} AND {predicate})";
    }

    private void Add(string statement)
    {
        // Each statement contains the original DELETE predicate exactly once, including
        // its original concurrency values, null checks and ODBC parameter order.
        IRelationalCommandBuilder builder = dependencies.CommandBuilderFactory.Create();
        builder.Append(statement);
        foreach (IRelationalParameter parameter in parameters)
        {
            builder.AddParameter(parameter);
        }

        this._commands.Add(builder.Build());
    }
}
