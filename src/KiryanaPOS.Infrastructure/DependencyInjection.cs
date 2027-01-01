using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KiryanaPOS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string? contentRootPath = null)
    {
        var configuredConnectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is required.");

        var connectionString = BuildSqliteConnectionString(configuredConnectionString, contentRootPath ?? AppContext.BaseDirectory);

        services.AddDbContext<KiryanaDbContext>(options =>
            options.UseSqlite(connectionString, sqlite =>
                sqlite.MigrationsAssembly(typeof(KiryanaDbContext).Assembly.FullName)));

        services.AddScoped<INumberSequenceAllocator, NumberSequenceAllocator>();
        services.AddScoped<DatabaseInitializer>();

        services.AddScoped<IStoreSetupService, StoreSetupSeeder>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<IPartyService, PartyService>();
        services.AddScoped<ISalesService, SalesService>();
        services.AddScoped<IPurchasingService, PurchasingService>();
        services.AddScoped<ICashService, CashService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IFinanceAdminService, FinanceAdminService>();
        services.AddScoped<IBackupService, BackupService>();
        services.AddScoped<IPrintService, PrintService>();
        services.AddScoped<ISystemManagementService, SystemManagementService>();

        return services;
    }

    /// <summary>
    /// Resolves relative SQLite paths against the API content root so database files never
    /// depend on the process working directory.
    /// </summary>
    public static string BuildSqliteConnectionString(string configuredConnectionString, string basePath)
    {
        var builder = new SqliteConnectionStringBuilder(configuredConnectionString);
        if (!string.IsNullOrWhiteSpace(builder.DataSource)
            && !builder.DataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase)
            && !Path.IsPathRooted(builder.DataSource))
        {
            builder.DataSource = Path.GetFullPath(Path.Combine(basePath, builder.DataSource));
        }

        return builder.ToString();
    }
}
