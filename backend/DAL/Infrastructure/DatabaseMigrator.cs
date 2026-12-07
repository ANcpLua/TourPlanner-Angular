using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;

namespace DAL.Infrastructure;

/// <summary>
/// Brings the database schema up to date at startup, so a fresh PostgreSQL database
/// gets its tables before the first request.
/// </summary>
public static partial class DatabaseMigrator
{
    /// <summary>
    /// Applies pending migrations, retrying while the database is not reachable yet
    /// (for example while PostgreSQL is still starting). Non-relational providers such as
    /// EF Core InMemory have no migrations and are left alone.
    /// </summary>
    public static Task MigrateAsync(
        DatabaseFacade database,
        int maxAttempts,
        TimeSpan retryDelay,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        return database.IsRelational()
            ? RetryWhileUnavailableAsync(database.MigrateAsync, maxAttempts, retryDelay, logger, cancellationToken)
            : Task.CompletedTask;
    }

    internal static async Task RetryWhileUnavailableAsync(
        Func<CancellationToken, Task> action,
        int maxAttempts,
        TimeSpan retryDelay,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await action(cancellationToken);
                return;
            }
            catch (Exception exception) when (attempt < maxAttempts && IsTransient(exception))
            {
                LogDatabaseUnavailable(logger, attempt, maxAttempts, retryDelay, exception.Message);
                await Task.Delay(retryDelay, cancellationToken);
            }
        }
    }

    internal static bool IsTransient(Exception? exception)
    {
        return exception switch
        {
            null => false,
            DbException { IsTransient: true } => true,
            _ => IsTransient(exception.InnerException)
        };
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Database not reachable yet (attempt {Attempt} of {MaxAttempts}), retrying in {RetryDelay}: {Reason}")]
    private static partial void LogDatabaseUnavailable(
        ILogger logger, int attempt, int maxAttempts, TimeSpan retryDelay, string reason);
}
