#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Text;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal
{
    /// <summary>Maps named raw SQL parameters to ODBC's positional bindings without interpolating values.</summary>
    internal static class OpenEdgeParameterBinder
    {
        private static bool HasOutputSize(DbParameter parameter)
        {
            if (parameter.Size == 0)
            {
                return false;
            }

            // OdbcParameter.Size reports the input length when no size has been set. Inspect
            // a copy without the input to distinguish that fallback from a caller's buffer size.
            if (parameter.Value is string value && parameter.Size == value.Length && parameter is ICloneable cloneable)
            {
                DbParameter copy = (DbParameter)cloneable.Clone();
                copy.Value = DBNull.Value;
                return copy.Size != 0;
            }

            return true;
        }

        internal static void Bind(DbCommand command)
        {
            foreach (DbParameter parameter in command.Parameters)
            {
                // ODBC needs an explicit output buffer even if a string input has a value.
                if (parameter.Direction is ParameterDirection.Output or ParameterDirection.InputOutput
                    && parameter.DbType is DbType.String or DbType.AnsiString or DbType.StringFixedLength or DbType.AnsiStringFixedLength
                    && !HasOutputSize(parameter))
                {
                    parameter.Size = OpenEdgeTypeMappingSource.VARCHAR_MAX_SIZE;
                }
            }

            string sql = command.CommandText;
            if (command.CommandType != CommandType.Text || command.Parameters.Count == 0 || !sql.Contains('@'))
            {
                return;
            }

            Dictionary<string, DbParameter> names = new Dictionary<string, DbParameter>(StringComparer.OrdinalIgnoreCase);
            foreach (DbParameter parameter in command.Parameters)
            {
                string name = parameter.ParameterName;
                if (!string.IsNullOrEmpty(name))
                {
                    names.TryAdd(name.StartsWith('@') ? name : "@" + name, parameter);
                }
            }

            HashSet<DbParameter> named = new HashSet<DbParameter>(ReferenceEqualityComparer.Instance);
            List<DbParameter?> bindings = new List<DbParameter?>();
            StringBuilder text = new StringBuilder(sql.Length);
            int copied = 0;
            foreach ((int offset, int length) in FindMarkers(sql))
            {
                if (sql[offset] == '?')
                {
                    bindings.Add(null);
                }
                else if (names.TryGetValue(sql.Substring(offset, length), out DbParameter? parameter))
                {
                    text.Append(sql, copied, offset - copied).Append('?');
                    copied = offset + length;
                    bool repeated = !named.Add(parameter);
                    bindings.Add(BindNamedInput(parameter, repeated));
                }
            }

            if (named.Count == 0)
            {
                return;
            }

            // Reserve all named bindings first. An earlier '?' must not consume a later named parameter.
            int position = 0;
            foreach (DbParameter parameter in command.Parameters)
            {
                if (named.Contains(parameter))
                {
                    continue;
                }

                while (position < bindings.Count && bindings[position] != null)
                {
                    position++;
                }

                if (position == bindings.Count)
                {
                    throw new InvalidOperationException("A supplied OpenEdge parameter has no matching SQL marker.");
                }

                bindings[position++] = parameter;
            }

            if (bindings.Contains(null))
            {
                throw new InvalidOperationException("A positional OpenEdge SQL marker has no corresponding parameter.");
            }

            command.CommandText = text.Append(sql, copied, sql.Length - copied).ToString();
            command.Parameters.Clear();
            foreach (DbParameter? parameter in bindings)
            {
                command.Parameters.Add(parameter!);
            }
        }

        private static DbParameter BindNamedInput(DbParameter parameter, bool repeated)
        {
            // ODBC defines Size as the maximum character count for a variable Unicode
            // input. DataDirect can reject an oversized buffer instead of applying the
            // caller's limit. Work on a copy so the caller can reuse the original value.
            if (parameter is not OdbcParameter
                {
                    Direction: ParameterDirection.Input, OdbcType: OdbcType.NVarChar,
                    Size: > 0, Value: string value
                } || parameter.Size >= value.Length)
            {
                return repeated ? CloneInput(parameter) : parameter;
            }

            int size = parameter.Size;
            if (char.IsSurrogatePair(value, size - 1))
            {
                throw new ArgumentException("The input size would split a Unicode surrogate pair.", nameof(parameter));
            }

            DbParameter copy = CloneInput(parameter);
            copy.Value = value[..size];
            return copy;
        }

        private static DbParameter CloneInput(DbParameter parameter)
        {
            if (parameter.Direction != ParameterDirection.Input || parameter is not ICloneable cloneable)
            {
                throw new InvalidOperationException("Only cloneable input parameters can occur more than once in OpenEdge SQL.");
            }

            return (DbParameter)cloneable.Clone();
        }

        private static IEnumerable<(int Offset, int Length)> FindMarkers(string sql)
        {
            for (int i = 0; i < sql.Length; i++)
            {
                char current = sql[i];
                char next = i + 1 < sql.Length ? sql[i + 1] : '\0';
                if (current is '\'' or '"' or '[' or '`')
                {
                    i = SkipQuotedText(sql, i, current == '[' ? ']' : current);
                }
                else if (current == '-' && next == '-')
                {
                    while (i < sql.Length && sql[i] is not ('\r' or '\n'))
                    {
                        i++;
                    }
                }
                else if (current == '/' && next == '*')
                {
                    i = SkipBlockComment(sql, i);
                }
                else if (current == '?')
                {
                    yield return (i, 1);
                }
                else if (current == '@' && next == '@')
                {
                    i++;
                }
                else if (current == '@' && IsNameCharacter(next)
                    && (i == 0 || (sql[i - 1] != '@' && !IsNameCharacter(sql[i - 1]))))
                {
                    int start = i;
                    while (i + 1 < sql.Length && IsNameCharacter(sql[i + 1]))
                    {
                        i++;
                    }

                    yield return (start, i - start + 1);
                }
            }
        }

        internal static bool IsNameCharacter(char value)
            => char.IsLetterOrDigit(value) || value is '_' or '$' or '#';

        private static int SkipQuotedText(string sql, int offset, char delimiter)
        {
            for (int i = offset + 1; i < sql.Length; i++)
            {
                if (sql[i] == delimiter)
                {
                    if (i + 1 == sql.Length || sql[i + 1] != delimiter)
                    {
                        return i;
                    }

                    i++;
                }
            }

            return sql.Length;
        }

        private static int SkipBlockComment(string sql, int offset)
        {
            int depth = 1;
            for (int i = offset + 2; i + 1 < sql.Length; i++)
            {
                if (sql[i] == '/' && sql[i + 1] == '*')
                {
                    depth++;
                    i++;
                }
                else if (sql[i] == '*' && sql[i + 1] == '/')
                {
                    i++;
                    if (--depth == 0)
                    {
                        return i;
                    }
                }
            }

            return sql.Length;
        }
    }
}
