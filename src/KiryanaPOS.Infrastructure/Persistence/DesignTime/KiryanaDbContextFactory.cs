using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace KiryanaPOS.Infrastructure.Persistence.DesignTime;

/// <summary>Used only by <c>dotnet ef</c>. Runtime configuration comes from the API's appsettings.</summary>
public sealed class KiryanaDbContextFactory : IDesignTimeDbContextFactory<KiryanaDbContext>
{
    public KiryanaDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("KIRYANA_CONNECTION_STRING")
                               ?? "Data Source=kiryana-design.db;Foreign Keys=True;Default Timeout=15";

        var options = new DbContextOptionsBuilder<KiryanaDbContext>()
            .UseSqlite(connectionString, sqlite => sqlite.MigrationsAssembly(typeof(KiryanaDbContext).Assembly.FullName))
            .Options;

        return new KiryanaDbContext(options);
    }
}
