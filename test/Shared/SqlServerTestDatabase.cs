using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Indice.Testing;

/// <summary>Creates SQL Server (LocalDB) test databases while other test processes create theirs in parallel.</summary>
internal static class SqlServerTestDatabase
{
    private const int CouldNotLockModelDatabase = 1807;
    private const int MaxAttempts = 10;

    /// <summary>
    /// Same as <see cref="DatabaseFacade.EnsureCreatedAsync(CancellationToken)"/>, but retried when <c>CREATE DATABASE</c> loses the race
    /// for the exclusive lock on 'model' (error 1807) to a concurrent creation, which SQL Server reports instead of waiting.
    /// </summary>
    /// <remarks>
    /// Deliberately not serialized with a cross-process lock: test processes block thread-pool threads on sync-over-async calls, so a
    /// lock holder can wait a long time for a thread to run the continuation that releases it, stalling every other process.
    /// </remarks>
    /// <returns><see langword="true"/> if the database schema was created, <see langword="false"/> if it already existed.</returns>
    public static async Task<bool> EnsureCreatedWithRetryAsync(this DatabaseFacade database, CancellationToken cancellationToken = default) {
        for (var attempt = 1; ; attempt++) {
            try {
                return await database.EnsureCreatedAsync(cancellationToken);
            } catch (Exception exception) when (attempt < MaxAttempts && IsModelLockContention(exception)) {
                // Jittered so the colliding creations spread out instead of retrying in lockstep.
                await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(100, 500) * attempt), cancellationToken);
            }
        }
    }

    private static bool IsModelLockContention(Exception? exception) {
        for (; exception is not null; exception = exception.InnerException) {
            if (exception is SqlException sqlException && sqlException.Errors.Cast<SqlError>().Any(error => error.Number == CouldNotLockModelDatabase)) {
                return true;
            }
        }
        return false;
    }
}
