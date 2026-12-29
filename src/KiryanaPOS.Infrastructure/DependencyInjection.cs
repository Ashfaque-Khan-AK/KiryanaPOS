using KiryanaPOS.Infrastructure.Persistence;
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

        return services;
    }

    /// <summary>
    /// Resolves relative SQLite paths against the content root (never the current working
    /// directory), enforces foreign keys, and creates the data directory if necessary.
    /// </summary>
    public static string BuildSqliteConnectionString(string connectionString, string contentRootPath)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (!string.IsNullOrWhiteSpace(builder.DataSource) && builder.DataSource != ":memory:")
        {
            if (!Path.IsPathRooted(builder.DataSource))
            {
                builder.DataSource = Path.GetFullPath(Path.Combine(contentRootPath, builder.DataSource));
            }

            var directory = Path.GetDirectoryName(builder.DataSource);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        builder.ForeignKeys = true;
        if (builder.DefaultTimeout <= 0)
        {
            builder.DefaultTimeout = 15;
        }

        return builder.ToString();
    }
}
