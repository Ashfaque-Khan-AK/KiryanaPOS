using KiryanaPOS.Domain.Core;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Api;

/// <summary>
/// Captures correlation, HTTP and validated device attribution on the scoped DbContext for auditing.
/// Invalid or stale device headers are ignored for attribution; explicit request device ids remain
/// validated by the posting services.
/// </summary>
public static class PosRequestContextMiddleware
{
    public static IApplicationBuilder UsePosRequestContext(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var correlationId = Guid.TryParse(context.Request.Headers["X-Correlation-ID"].FirstOrDefault(), out var requestedCorrelation)
                ? requestedCorrelation
                : Guid.NewGuid();
            context.TraceIdentifier = correlationId.ToString("D");
            context.Response.Headers["X-Correlation-ID"] = context.TraceIdentifier;

            var db = context.RequestServices.GetRequiredService<KiryanaDbContext>();
            db.CurrentCorrelationId = correlationId;
            db.CurrentHttpMethod = context.Request.Method;
            db.CurrentPath = context.Request.Path.Value;
            db.CurrentIpAddress = context.Connection.RemoteIpAddress?.ToString();

            if (context.Items[typeof(User)] is User user
                && context.Request.Headers.TryGetValue("X-Device-Registration-Id", out var deviceHeader)
                && Guid.TryParse(deviceHeader.ToString(), out var deviceId))
            {
                var validDevice = await db.DeviceRegistrations.AnyAsync(
                    item => item.Id == deviceId
                            && item.StoreId == user.StoreId
                            && item.IsActive
                            && (item.BranchId == null || item.BranchId == user.HomeBranchId),
                    context.RequestAborted);
                if (validDevice)
                {
                    db.CurrentDeviceRegistrationId = deviceId;
                    context.Items["DeviceRegistrationId"] = deviceId;
                }
            }

            await next();
        });
}
