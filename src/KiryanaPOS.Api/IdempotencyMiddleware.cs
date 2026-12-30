using System.Security.Cryptography;
using System.Text;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.SystemManagement;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Api;

public static class IdempotencyMiddleware
{
    private const string HeaderName = "Idempotency-Key";
    private const int MaxKeyLength = 128;
    private const int MaxStoredBodyLength = 16_000;
    private static readonly TimeSpan Retention = TimeSpan.FromHours(24);

    public static IApplicationBuilder UseIdempotency(this IApplicationBuilder app)
    {
        return app.Use(async (http, next) =>
        {
            if (!ShouldHandle(http) || http.Items[typeof(User)] is not User user)
            {
                await next(http);
                return;
            }

            if (!http.Request.Headers.TryGetValue(HeaderName, out var headerValues))
            {
                await next(http);
                return;
            }

            if (headerValues.Count != 1)
            {
                await ProblemWriter.WriteAsync(http, 400, "idempotency_key_invalid", "Provide exactly one Idempotency-Key header value.");
                return;
            }

            var key = headerValues.ToString().Trim();
            if (key.Length is < 1 or > MaxKeyLength || key.Any(char.IsControl))
            {
                await ProblemWriter.WriteAsync(http, 400, "idempotency_key_invalid", "Idempotency-Key must be 1 to 128 printable characters.");
                return;
            }

            var operation = $"{http.Request.Method} {http.Request.Path}";
            if (operation.Length > 128)
            {
                operation = operation[..128];
            }

            var requestHash = await ComputeRequestHashAsync(http, user.StoreId, cancellationToken: http.RequestAborted);
            var scopeFactory = http.RequestServices.GetRequiredService<IServiceScopeFactory>();
            var claim = await ClaimAsync(
                scopeFactory,
                user.StoreId,
                operation,
                key,
                requestHash,
                http.RequestAborted);

            if (claim.Existing is not null)
            {
                await HandleExistingAsync(http, claim.Existing, requestHash);
                return;
            }

            var originalBody = http.Response.Body;
            await using var captured = new MemoryStream();
            http.Response.Body = captured;
            try
            {
                await next(http);
                var responseStatus = http.Response.StatusCode;
                var responseBytes = captured.ToArray();
                http.Response.Body = originalBody;
                if (responseBytes.Length > 0)
                {
                    await originalBody.WriteAsync(responseBytes, http.RequestAborted);
                }

                var storedBody = responseBytes.Length <= MaxStoredBodyLength
                    ? Encoding.UTF8.GetString(responseBytes)
                    : null;
                await CompleteSafelyAsync(scopeFactory, claim.ClaimedId!.Value, responseStatus, storedBody);
            }
            catch
            {
                http.Response.Body = originalBody;
                await FailSafelyAsync(scopeFactory, claim.ClaimedId!.Value);
                throw;
            }
            finally
            {
                http.Response.Body = originalBody;
            }
        });
    }

    private static bool ShouldHandle(HttpContext http)
    {
        if (!http.Request.Path.StartsWithSegments("/api"))
        {
            return false;
        }

        return HttpMethods.IsPost(http.Request.Method)
               || HttpMethods.IsPut(http.Request.Method)
               || HttpMethods.IsPatch(http.Request.Method)
               || HttpMethods.IsDelete(http.Request.Method);
    }

    private static async Task<string> ComputeRequestHashAsync(
        HttpContext http,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var prefix = $"{storeId:D}\n{http.Request.Method.ToUpperInvariant()}\n{http.Request.Path}\n{http.Request.QueryString}\n";
        hash.AppendData(Encoding.UTF8.GetBytes(prefix));
        http.Request.EnableBuffering();
        if (http.Request.Body.CanSeek)
        {
            http.Request.Body.Position = 0;
        }

        var buffer = new byte[64 * 1024];
        while (true)
        {
            var read = await http.Request.Body.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            hash.AppendData(buffer, 0, read);
        }

        if (http.Request.Body.CanSeek)
        {
            http.Request.Body.Position = 0;
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static async Task<ClaimResult> ClaimAsync(
        IServiceScopeFactory scopeFactory,
        Guid storeId,
        string operation,
        string key,
        string requestHash,
        CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<KiryanaDbContext>();
        await using var transaction = await db.BeginImmediateAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var existing = await db.IdempotencyKeys.FirstOrDefaultAsync(
            item => item.StoreId == storeId
                    && item.Operation == operation
                    && item.IdempotencyKeyValue == key,
            cancellationToken);

        if (existing is not null && existing.ExpiresAtUtc <= now)
        {
            db.IdempotencyKeys.Remove(existing);
            await db.SaveChangesAsync(cancellationToken);
            existing = null;
        }

        if (existing is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return new ClaimResult(null, new ExistingKey(
                existing.RequestHash,
                existing.Status,
                existing.ResponseStatusCode,
                existing.ResponseBody));
        }

        var entity = new IdempotencyKey
        {
            StoreId = storeId,
            IdempotencyKeyValue = key,
            Operation = operation,
            RequestHash = requestHash,
            Status = IdempotencyStatus.InProgress,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.Add(Retention)
        };
        db.IdempotencyKeys.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ClaimResult(entity.Id, null);
    }

    private static async Task HandleExistingAsync(HttpContext http, ExistingKey existing, string requestHash)
    {
        if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
        {
            await ProblemWriter.WriteAsync(http, 409, "idempotency_conflict", "This Idempotency-Key was already used with a different request.");
            return;
        }

        switch (existing.Status)
        {
            case IdempotencyStatus.Completed:
                http.Response.StatusCode = existing.ResponseStatusCode ?? StatusCodes.Status200OK;
                if (existing.ResponseBody is not null)
                {
                    http.Response.ContentType = "application/json; charset=utf-8";
                    await http.Response.WriteAsync(existing.ResponseBody, http.RequestAborted);
                }

                return;
            case IdempotencyStatus.InProgress:
                await ProblemWriter.WriteAsync(http, 409, "idempotency_in_progress", "A request with this Idempotency-Key is still processing. Retry shortly.");
                return;
            default:
                await ProblemWriter.WriteAsync(http, 409, "idempotency_failed", "The earlier request with this Idempotency-Key failed. Retry with a new key.");
                return;
        }
    }

    private static async Task CompleteSafelyAsync(
        IServiceScopeFactory scopeFactory,
        Guid id,
        int statusCode,
        string? responseBody)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<KiryanaDbContext>();
            var entity = await db.IdempotencyKeys.FirstOrDefaultAsync(item => item.Id == id);
            if (entity is null)
            {
                return;
            }

            entity.Status = IdempotencyStatus.Completed;
            entity.ResponseStatusCode = statusCode;
            entity.ResponseBody = responseBody;
            entity.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }
        catch
        {
            // The operation itself has already completed. Leave the key InProgress so a
            // concurrent retry is rejected rather than duplicating a committed command.
        }
    }

    private static async Task FailSafelyAsync(IServiceScopeFactory scopeFactory, Guid id)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<KiryanaDbContext>();
            var entity = await db.IdempotencyKeys.FirstOrDefaultAsync(item => item.Id == id);
            if (entity is null)
            {
                return;
            }

            entity.Status = IdempotencyStatus.Failed;
            entity.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }
        catch
        {
            // Preserve the original endpoint exception.
        }
    }

    private sealed record ClaimResult(Guid? ClaimedId, ExistingKey? Existing);

    private sealed record ExistingKey(
        string RequestHash,
        IdempotencyStatus Status,
        int? ResponseStatusCode,
        string? ResponseBody);
}
