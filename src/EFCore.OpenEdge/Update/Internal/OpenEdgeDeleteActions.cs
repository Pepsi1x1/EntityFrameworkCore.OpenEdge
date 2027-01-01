#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;

namespace EntityFrameworkCore.OpenEdge.Update.Internal;

/// <summary>Plans set-based changes for untracked dependents before deleting principals.</summary>
internal sealed class OpenEdgeDeleteActions(
    ISqlGenerationHelper sql,
    IRelationalCommandBuilderFactory factory,
    IReadOnlyList<IRelationalParameter> parameters,
    bool bulk)
{
    private readonly List<IRelationalCommand> _commands = [];
    private readonly HashSet<string> _path = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private ISqlGenerationHelper Sql => sql;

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

        OpenEdgeDeleteActions actions = new OpenEdgeDeleteActions(
            dependencies.SqlGenerationHelper, dependencies.CommandBuilderFactory, parameters, bulk: false);
        actions.Visit(command.Table, generator.GetDeletePredicate(command));
        return actions._commands;
    }

    internal static IReadOnlyList<IRelationalCommand> ForBulkDelete(
        ITable table, string predicate, ISqlGenerationHelper helper,
        IRelationalCommandBuilderFactory commandFactory, IReadOnlyList<IRelationalParameter> keyParameters)
    {
        OpenEdgeDeleteActions actions = new OpenEdgeDeleteActions(helper, commandFactory, keyParameters, bulk: true);
        actions.Visit(table, predicate);
        return actions._commands;
    }

    private void Visit(ITable principal, string predicate)
    {
        this._path.Add(principal.Name);
        foreach (IForeignKeyConstraint constraint in this.References(principal))
        {
            DeleteBehavior? action = this.GetAction(constraint);
            if (!action.HasValue)
            {
                continue;
            }

            ITable dependent = constraint.Table;
            if (this._path.Contains(dependent.Name))
            {
                throw new NotSupportedException("OpenEdge cascades cannot revisit a table name on the same delete path.");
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

    private IEnumerable<IForeignKeyConstraint> References(ITable principal)
    {
        if (!bulk)
        {
            return principal.ReferencingForeignKeyConstraints;
        }

        // Concrete sibling tables can reference one another. Delete the referencing
        // siblings first without changing unrelated optional relationships.
        List<IForeignKeyConstraint> pending = principal.ReferencingForeignKeyConstraints
            .Where(constraint => this.GetAction(constraint).HasValue).ToList();
        List<IForeignKeyConstraint> ordered = [];
        while (pending.Count != 0)
        {
            int index = pending.FindIndex(candidate => !pending.Any(other => other.Table != candidate.Table
                && other.Table.ForeignKeyConstraints.Any(key => key.PrincipalTable == candidate.Table)));
            if (index < 0)
            {
                throw new NotSupportedException("OpenEdge cannot order bulk deletes across cyclic sibling relationships.");
            }

            ordered.Add(pending[index]);
            pending.RemoveAt(index);
        }

        return ordered;
    }

    private DeleteBehavior? GetAction(IForeignKeyConstraint constraint)
    {
        DeleteBehavior?[] actions = constraint.MappedForeignKeys.Select(this.GetAction).Distinct().ToArray();
        if (actions.Length > 1)
        {
            throw new NotSupportedException($"All mappings of '{constraint.Name}' must agree on the OpenEdge delete action.");
        }

        return actions.SingleOrDefault();
    }

    private DeleteBehavior? GetAction(IForeignKey key)
    {
        if (!bulk)
        {
            return key.GetOpenEdgeSaveChangesAction();
        }

        // A TPT dependent spans several rows. Retire the derived rows of an opted-in
        // dependent before its base row, while leaving unrelated FKs restrictive.
        bool derivedRow = this._path.Count > 1 && !key.IsOwnership
            && key.RequiresCascadeMetadata() && key.DeleteBehavior == DeleteBehavior.Cascade;
        return derivedRow || key.HasOpenEdgeBulkDeleteCascade() ? DeleteBehavior.Cascade : null;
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
        IRelationalCommandBuilder builder = factory.Create();
        builder.Append(statement);
        foreach (IRelationalParameter parameter in parameters)
        {
            builder.AddParameter(parameter);
        }

        this._commands.Add(builder.Build());
    }
}
