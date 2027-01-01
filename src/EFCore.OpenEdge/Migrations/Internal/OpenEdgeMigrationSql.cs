using System;

namespace EntityFrameworkCore.OpenEdge.Migrations.Internal;

/// <summary>Identifies standalone migration comments without interpreting executable SQL.</summary>
internal static class OpenEdgeMigrationSql
{
    internal static bool IsCommentOnly(ReadOnlySpan<char> sql)
    {
        sql = sql.Trim().TrimEnd(';').TrimEnd();
        do
        {
            if (sql.StartsWith("--", StringComparison.Ordinal))
            {
                int newline = sql.IndexOfAny('\r', '\n');
                if (newline < 0)
                {
                    return true;
                }

                sql = sql[newline..].TrimStart();
            }
            else if (sql.StartsWith("/*", StringComparison.Ordinal))
            {
                sql = sql[2..];
                int end = sql.IndexOf("*/", StringComparison.Ordinal);
                if (end < 0 || sql[..end].Contains("/*", StringComparison.Ordinal))
                {
                    // Leave unterminated or ambiguous nested comments for the server to diagnose.
                    return false;
                }

                sql = sql[(end + 2)..].TrimStart();
            }
            else
            {
                return false;
            }
        } while (!sql.IsEmpty);

        return true;
    }
}
