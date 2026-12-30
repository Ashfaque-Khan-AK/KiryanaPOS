using System.Data;
using KiryanaPOS.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace KiryanaPOS.Infrastructure.Persistence;

public sealed class DatabaseInitializer
{
    private readonly KiryanaDbContext _dbContext;
    private readonly IStoreSetupService _storeSetup;
    private readonly ILogger<DatabaseInitializer> _logger;

    public DatabaseInitializer(
        KiryanaDbContext dbContext,
        IStoreSetupService storeSetup,
        ILogger<DatabaseInitializer> logger)
    {
        _dbContext = dbContext;
        _storeSetup = storeSetup;
        _logger = logger;
    }

    /// <summary>
    /// Applies pending migrations, enables WAL mode and creates the baseline store configuration
    /// on first run. WAL lets readers continue while a single writer commits, which keeps LAN
    /// terminals responsive during a sale.
    /// </summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.Database.MigrateAsync(cancellationToken);

        var connection = _dbContext.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA journal_mode=WAL;";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }

        await _storeSetup.EnsureSeededAsync(cancellationToken);
        _logger.LogInformation("Database is migrated, in WAL mode and seeded.");
    }
}
