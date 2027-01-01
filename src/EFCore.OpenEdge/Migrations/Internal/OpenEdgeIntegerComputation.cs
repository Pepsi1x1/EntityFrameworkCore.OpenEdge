#nullable enable

using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace EntityFrameworkCore.OpenEdge.Migrations.Internal;

/// <summary>Compiles integer expressions into the two row triggers needed for an OpenEdge table.</summary>
internal static partial class OpenEdgeIntegerComputation
{
    // Only resolved one-based ordinals and canonical integer literals may enter the Java body.
    // A user-supplied identifier or SQL fragment must never become executable Java.
    private const string OPERAND = """(?:"(?:[^"]|"")+"|[a-zA-Z_][a-zA-Z_0-9]*|[+-]?[0-9]+)""";

    [GeneratedRegex(@"\A\s*(" + OPERAND + @")\s*([-+*])\s*(" + OPERAND + @")\s*\z", RegexOptions.CultureInvariant)]
    private static partial Regex ExpressionPattern();

    internal static bool HasDedicatedTriggers(IColumn column)
    {
        if (!IsInteger(column.ProviderClrType, column.StoreType) || column.ComputedColumnSql == null
            || column.IsStored == false || column.Collation != null || column.DefaultValue != null || column.DefaultValueSql != null)
        {
            return false;
        }

        Match expression = ExpressionPattern().Match(column.ComputedColumnSql);
        // Multiple computed columns share the same trigger pair. Never remove it from one of them in isolation.
        return expression.Success
            && !column.Table.Columns.Any(other => other != column && other.ComputedColumnSql != null)
            && IsValidInput(column.Table, expression.Groups[1].Value)
            && IsValidInput(column.Table, expression.Groups[3].Value);
    }

    private static bool IsValidInput(ITable table, string token)
    {
        if (int.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
        {
            return true;
        }

        string name = ReadName(token);
        IColumn? input = table.Columns.FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
        return input is { IsNullable: false, ComputedColumnSql: null } && IsInteger(input.ProviderClrType, input.StoreType);
    }

    internal static string Compile(CreateTableOperation table, AddColumnOperation target, int ordinal)
    {
        if (target.ComputedColumnSql == null || target.IsStored == false || !IsInteger(target)
            || target.Collation != null || target.DefaultValue != null || target.DefaultValueSql != null)
        {
            return string.Empty;
        }

        Match expression = ExpressionPattern().Match(target.ComputedColumnSql);
        if (!expression.Success)
        {
            return string.Empty;
        }

        string left = ReadOperand(table, expression.Groups[1].Value);
        string right = ReadOperand(table, expression.Groups[3].Value);
        string method = expression.Groups[2].Value switch
        {
            "+" => "addExact",
            "-" => "subtractExact",
            "*" => "multiplyExact",
            _ => throw new InvalidOperationException("Unknown integer operator.")
        };
        return FormattableString.Invariant(
            $"NEWROW.setValue({ordinal}, Integer.valueOf(Math.{method}({left}, {right})));");
    }

    private static string ReadOperand(CreateTableOperation table, string token)
    {
        if (int.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number))
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }

        string name = ReadName(token);
        for (int index = 0; index < table.Columns.Count; index++)
        {
            AddColumnOperation input = table.Columns[index];
            if (!string.Equals(name, input.Name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // A computed dependency would need an evaluation order. A nullable input
            // also requires SQL null propagation before calling the Java arithmetic API.
            if (input.IsNullable || input.ComputedColumnSql != null || !IsInteger(input))
            {
                break;
            }

            return FormattableString.Invariant($"((Integer) NEWROW.getValue({index + 1}, INTEGER)).intValue()");
        }

        throw new NotSupportedException(
            $"Computed integer expressions on '{table.Name}' require non-null, non-computed integer inputs or Int32 literals.");
    }

    private static string ReadName(string token)
        => token[0] == '"' ? token[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal) : token;

    private static bool IsInteger(ColumnOperation column)
        => IsInteger(column.ClrType, column.ColumnType);

    private static bool IsInteger(Type clrType, string? storeType)
        => clrType == typeof(int)
            && (storeType == null || string.Equals(storeType, "int", StringComparison.OrdinalIgnoreCase)
                || string.Equals(storeType, "integer", StringComparison.OrdinalIgnoreCase));
}
