using KiryanaPOS.Contracts.Health;
using KiryanaPOS.Infrastructure;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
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
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (builder.Configuration.GetValue("Database:ApplyMigrationsOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    await initializer.InitializeAsync();
}

var health = app.MapGroup("/api/health").WithTags("Health");

health.MapGet("/live", () =>
{
    var payload = new HealthResponse("Healthy", "KiryanaPOS.Api", DateTimeOffset.UtcNow);
    return TypedResults.Ok(payload);
})
.WithName("GetLiveness");

health.MapGet("/ready", async Task<Results<Ok<HealthResponse>, ProblemHttpResult>> (
    KiryanaDbContext dbContext,
    CancellationToken cancellationToken) =>
{
    try
    {
        var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        var pending = await dbContext.Database.GetPendingMigrationsAsync(cancellationToken);
        if (canConnect && !pending.Any())
        {
            return TypedResults.Ok(new HealthResponse("Healthy", "KiryanaPOS.Api", DateTimeOffset.UtcNow));
        }
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        Log.Warning(ex, "Readiness check failed while contacting the local database");
    }

    return TypedResults.Problem(
        title: "Service unavailable",
        detail: "The local database is not reachable or has pending migrations.",
        statusCode: StatusCodes.Status503ServiceUnavailable);
})
.WithName("GetReadiness");

app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

app.Run();

/// <summary>Exposed for WebApplicationFactory based API tests in later milestones.</summary>
public partial class Program;
