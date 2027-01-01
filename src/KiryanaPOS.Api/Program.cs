using System.Text.Json;
using KiryanaPOS.Api;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Health;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Infrastructure;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

var logDirectory = Path.Combine(builder.Environment.ContentRootPath, "logs");
Directory.CreateDirectory(logDirectory);

builder.Host.UseSerilog((context, services, loggerConfiguration) =>
{
    loggerConfiguration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File(
            Path.Combine(logDirectory, "kiryana-.log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14,
            shared: true);
});

builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddScoped<DemoDataSeeder>();
builder.Services.AddHostedService<BackupSchedulerService>();
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "KiryanaPOS API",
        Version = "v1",
        Description = "Offline-first Kiryana POS and accounting API. The host process is the only component that accesses SQLite."
    });
});

var configuredUrls = builder.Configuration["Urls"];
if (!string.IsNullOrWhiteSpace(configuredUrls))
{
    var urls = configuredUrls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    foreach (var url in urls)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !uri.IsLoopback)
        {
            throw new InvalidOperationException(
                $"KiryanaPOS API is loopback-only in this release. Configured URL '{url}' is not a loopback address.");
        }
    }
}

var app = builder.Build();

var seedDemo = args.Any(argument =>
    string.Equals(argument, "--seed-demo", StringComparison.OrdinalIgnoreCase));
if (seedDemo || builder.Configuration.GetValue("Database:ApplyMigrationsOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    await initializer.InitializeAsync();

    if (seedDemo)
    {
        try
        {
            var seeder = scope.ServiceProvider.GetRequiredService<DemoDataSeeder>();
            var result = await seeder.SeedAsync();
            Console.WriteLine(result.ToConsoleSummary());
            return;
        }
        catch (AppException exception)
        {
            Console.Error.WriteLine($"Demo data seeding failed: [{exception.Code}] {exception.Message}");
            Environment.ExitCode = 1;
            return;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Demo data seeding failed: {exception}");
            Environment.ExitCode = 1;
            return;
        }
    }
}

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (AppException exception)
    {
        await ProblemWriter.WriteAsync(context, exception.StatusCode, exception.Code, exception.Message);
    }
    catch (BadHttpRequestException exception)
    {
        app.Logger.LogWarning(exception, "Invalid HTTP request for {Path}", context.Request.Path);
        await ProblemWriter.WriteAsync(context, exception.StatusCode, "invalid_request", "The request body or parameters could not be read.");
    }
    catch (JsonException exception)
    {
        app.Logger.LogWarning(exception, "Invalid JSON for {Path}", context.Request.Path);
        await ProblemWriter.WriteAsync(context, 400, "invalid_json", "The request body contains invalid JSON.");
    }
    catch (DbUpdateConcurrencyException exception)
    {
        app.Logger.LogWarning(exception, "Concurrency conflict for {Path}", context.Request.Path);
        await ProblemWriter.WriteAsync(context, 409, "concurrency_conflict", "The record was changed by another operation. Reload and try again.");
    }
    catch (Exception exception)
    {
        app.Logger.LogError(exception, "Unhandled error for {Method} {Path}", context.Request.Method, context.Request.Path);
        await ProblemWriter.WriteAsync(context, 500, "server_error", "An unexpected server error occurred. Check the API log for details.");
    }
});

app.UseStatusCodePages();
app.Use(async (context, next) =>
{
    if (context.Connection.RemoteIpAddress is { } remoteIp && !System.Net.IPAddress.IsLoopback(remoteIp))
    {
        await ProblemWriter.WriteAsync(context, StatusCodes.Status403Forbidden, "loopback_only",
            "This release accepts API requests from the local computer only.");
        return;
    }

    await next();
});
app.UseRouting();
app.UseSessionAuthorization();
app.UsePosRequestContext();
app.UseIdempotency();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
app.MapGet("/api/health/live", () => Results.Ok(new HealthResponse("Healthy", "live", DateTimeOffset.UtcNow)))
    .WithTags("Health")
    .WithName("GetLiveness");
app.MapGet("/api/health/ready", async (KiryanaDbContext db, CancellationToken cancellationToken) =>
    {
        var canConnect = await db.Database.CanConnectAsync(cancellationToken);
        if (!canConnect)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Database unavailable",
                detail: "The API cannot connect to the configured database.");
        }

        var pendingMigrations = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        if (pendingMigrations.Count > 0)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Database migrations pending",
                detail: $"{pendingMigrations.Count} migration(s) have not been applied.");
        }

        return Results.Ok(new HealthResponse("Healthy", "ready", DateTimeOffset.UtcNow));
    })
    .WithTags("Health")
    .WithName("GetReadiness");

app.MapPosApi();
app.MapSecurityApi();

app.Run();

public partial class Program;
