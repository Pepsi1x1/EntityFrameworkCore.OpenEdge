using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EntityFrameworkCore.OpenEdge.Migrations.Internal;

/// <summary>Reports zero affected rows for migration comments that OpenEdge rejects as standalone SQL.</summary>
internal sealed class OpenEdgeMigrationCommentInterceptor : DbCommandInterceptor
{
    /// <inheritdoc />
    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
        => Intercept(command, eventData, result, CancellationToken.None);

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        InterceptionResult<int> intercepted = Intercept(command, eventData, result, cancellationToken);
        return ValueTask.FromResult(intercepted);
    }

    private static InterceptionResult<int> Intercept(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken)
    {
        if (result.HasResult || eventData.CommandSource != CommandSource.Migrations
            || command.CommandType != CommandType.Text || command.Parameters.Count != 0
            || !OpenEdgeMigrationSql.IsCommentOnly(command.CommandText))
        {
            return result;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return InterceptionResult<int>.SuppressWithResult(0);
    }
}
