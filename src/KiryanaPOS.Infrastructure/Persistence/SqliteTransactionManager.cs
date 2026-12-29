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
    public static async Task<IDbContextTransaction> BeginImmediateAsync(
        this KiryanaDbContext dbContext,
        CancellationToken cancellationToken = default)
    {
        var connection = (SqliteConnection)dbContext.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        var transaction = connection.BeginTransaction(IsolationLevel.Serializable, deferred: false);
        var efTransaction = await dbContext.Database.UseTransactionAsync(transaction, cancellationToken);
        return efTransaction ?? throw new InvalidOperationException("Unable to enlist the SQLite transaction in EF Core.");
    }
}
