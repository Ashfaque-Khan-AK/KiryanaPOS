using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests.Infrastructure;

/// <summary>
/// A real, file-backed SQLite database with the production migration and triggers applied.
/// In-memory databases are deliberately avoided because WAL, locking and file recovery are part
/// of the behaviour under test.
/// </summary>
internal sealed class SqliteTestDatabase : IAsyncDisposable
{
    private readonly string _directory;

    private SqliteTestDatabase(string directory, string databasePath, DbContextOptions<KiryanaDbContext> options)
    {
        _directory = directory;
        DatabasePath = databasePath;
        Options = options;
    }

    public string DatabasePath { get; }

    public DbContextOptions<KiryanaDbContext> Options { get; }

    public static async Task<SqliteTestDatabase> CreateAsync()
    {
        var directory = Path.Combine(Path.GetTempPath(), "KiryanaPOS.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "pos-test.db");

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true,
            DefaultTimeout = 15,
            Pooling = false
        }.ToString();

        var options = new DbContextOptionsBuilder<KiryanaDbContext>()
            .UseSqlite(connectionString, sqlite => sqlite.MigrationsAssembly(typeof(KiryanaDbContext).Assembly.FullName))
            .Options;

        var database = new SqliteTestDatabase(directory, databasePath, options);
        await using var context = database.CreateContext();
        await context.Database.MigrateAsync();

        await using (var command = context.Database.GetDbConnection().CreateCommand())
        {
            if (command.Connection!.State != System.Data.ConnectionState.Open)
            {
                await command.Connection.OpenAsync();
            }

            command.CommandText = "PRAGMA journal_mode=WAL;";
            await command.ExecuteScalarAsync();
        }

        return database;
    }

    public KiryanaDbContext CreateContext()
    {
        return new KiryanaDbContext(Options);
    }

    public async ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        await Task.Yield();

        if (Directory.Exists(_directory))
        {
            try
            {
                Directory.Delete(_directory, recursive: true);
            }
            catch (IOException)
            {
                // A failed cleanup must not fail an otherwise valid test run.
            }
        }
    }
}
