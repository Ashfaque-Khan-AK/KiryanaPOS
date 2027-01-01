using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Printing;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Reports;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Primitives;

namespace KiryanaPOS.IntegrationTests.Infrastructure;

/// <summary>
/// Seeds a real migrated SQLite database through the production StoreSetupSeeder and creates a
/// fresh DbContext and service per call, mirroring the API's per-request DI scope.
/// </summary>
internal sealed class PosTestHost : IAsyncDisposable
{
    private readonly SqliteTestDatabase _database;

    private PosTestHost(SqliteTestDatabase database)
    {
        _database = database;
    }

    public string DatabasePath => _database.DatabasePath;

    public static async Task<PosTestHost> CreateAsync()
    {
        var database = await SqliteTestDatabase.CreateAsync();
        var host = new PosTestHost(database);
        await host.SeedAsync();
        return host;
    }

    public KiryanaDbContext CreateContext() => _database.CreateContext();

    public async Task SeedAsync()
    {
        await using var context = CreateContext();
        var seeder = new StoreSetupSeeder(
            context,
            new NumberSequenceAllocator(context),
            new EmptyConfiguration(),
            NullLogger<StoreSetupSeeder>.Instance);
        await seeder.EnsureSeededAsync();
    }

    public async Task<TResult> CatalogAsync<TResult>(Func<ICatalogService, Task<TResult>> action)
    {
        await using var context = CreateContext();
        return await action(new CatalogService(context, new NumberSequenceAllocator(context)));
    }

    public async Task<TResult> PartyAsync<TResult>(Func<IPartyService, Task<TResult>> action)
    {
        await using var context = CreateContext();
        return await action(new PartyService(context, new NumberSequenceAllocator(context)));
    }

    public async Task<TResult> SalesAsync<TResult>(Func<ISalesService, Task<TResult>> action)
    {
        await using var context = CreateContext();
        return await action(new SalesService(context, new NumberSequenceAllocator(context)));
    }

    public async Task<TResult> PurchasingAsync<TResult>(Func<IPurchasingService, Task<TResult>> action)
    {
        await using var context = CreateContext();
        return await action(new PurchasingService(context, new NumberSequenceAllocator(context)));
    }

    public async Task<TResult> InventoryAsync<TResult>(Func<IInventoryService, Task<TResult>> action)
    {
        await using var context = CreateContext();
        return await action(new InventoryService(context, new NumberSequenceAllocator(context)));
    }

    public async Task<TResult> CashAsync<TResult>(Func<ICashService, Task<TResult>> action)
    {
        await using var context = CreateContext();
        return await action(new CashService(context, new NumberSequenceAllocator(context)));
    }

    public async Task<TResult> ReportsAsync<TResult>(Func<IReportService, Task<TResult>> action)
    {
        await using var context = CreateContext();
        return await action(new ReportService(context));
    }

    public async Task<TResult> FinanceAsync<TResult>(Func<IFinanceAdminService, Task<TResult>> action)
    {
        await using var context = CreateContext();
        return await action(new FinanceAdminService(context));
    }

    public async Task<TResult> BackupAsync<TResult>(Func<IBackupService, Task<TResult>> action) =>
        await BackupAsync(new Dictionary<string, string?>(), action);

    public async Task<TResult> BackupAsync<TResult>(
        IReadOnlyDictionary<string, string?> settings,
        Func<IBackupService, Task<TResult>> action)
    {
        await using var context = CreateContext();
        return await action(new BackupService(context, new DictionaryConfiguration(settings)));
    }

    public async Task<TResult> PrintAsync<TResult>(Func<IPrintService, Task<TResult>> action)
    {
        await using var context = CreateContext();
        return await action(new PrintService(context));
    }

    public async Task PrintAsync(Func<IPrintService, Task> action)
    {
        await using var context = CreateContext();
        await action(new PrintService(context));
    }

    public async Task<TResult> SystemAsync<TResult>(Func<ISystemManagementService, Task<TResult>> action)
    {
        await using var context = CreateContext();
        return await action(new SystemManagementService(context));
    }

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
    }

    private sealed class EmptyConfiguration : IConfiguration
    {
        public string? this[string key]
        {
            get => null;
            set => throw new NotSupportedException();
        }

        public IEnumerable<IConfigurationSection> GetChildren() => [];

        public IChangeToken GetReloadToken() => throw new NotSupportedException();

        public IConfigurationSection GetSection(string key) => throw new NotSupportedException();
    }

    private sealed class DictionaryConfiguration(IReadOnlyDictionary<string, string?> values) : IConfiguration
    {
        private readonly Dictionary<string, string?> _values = new(values, StringComparer.OrdinalIgnoreCase);

        public string? this[string key]
        {
            get => _values.GetValueOrDefault(key);
            set => throw new NotSupportedException();
        }

        public IEnumerable<IConfigurationSection> GetChildren() => [];

        public IChangeToken GetReloadToken() => throw new NotSupportedException();

        public IConfigurationSection GetSection(string key) => throw new NotSupportedException();
    }
}
