using System.Data;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace KiryanaPOS.Infrastructure.Persistence;

/// <summary>
/// Starts a SQLite write transaction with BEGIN IMMEDIATE. The write lock is acquired before the
/// first read, so stock checks, document-number allocation and ledger running balances are
/// serialized across every API request and terminal using the database file.
/// </summary>
public static class SqliteTransactionManager
{
    private const int MaxBusyAttempts = 5;

    public static async Task<IDbContextTransaction> BeginImmediateAsync(
        this KiryanaDbContext dbContext,
        CancellationToken cancellationToken = default)
    {
        var connection = (SqliteConnection)dbContext.Database.GetDbConnection();
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (connection.State != ConnectionState.Open)
                {
                    await connection.OpenAsync(cancellationToken);
                }

                var transaction = connection.BeginTransaction(IsolationLevel.Serializable, deferred: false);
                var efTransaction = await dbContext.Database.UseTransactionAsync(transaction, cancellationToken);
                return efTransaction ?? throw new InvalidOperationException("Unable to enlist the SQLite transaction in EF Core.");
            }
            catch (SqliteException exception) when (IsBusy(exception) && attempt < MaxBusyAttempts)
            {
                // SQLite uses a database-wide write lock. Short exponential backoff lets a
                // competing writer finish without surfacing a transient busy error to the user.
                await Task.Delay(TimeSpan.FromMilliseconds(40 * (1 << (attempt - 1))), cancellationToken);
            }
        }
    }

    private static bool IsBusy(SqliteException exception)
    {
        return exception.SqliteErrorCode is 5 or 6;
    }
}
