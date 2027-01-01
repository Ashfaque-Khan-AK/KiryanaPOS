using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.System;
using KiryanaPOS.IntegrationTests.Infrastructure;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class SystemManagementTests
{
    [Fact]
    public async Task Device_registration_upserts_revokes_and_rejects_active_fingerprint_conflicts()
    {
        await using var host = await PosTestHost.CreateAsync();
        var first = await host.SystemAsync(service => service.RegisterDeviceAsync(new RegisterDeviceRequest(
            "desk-01", "Counter 1", "f" + new string('a', 63), "Desktop", "Windows 11", "1.0.0", true, "Front counter")));
        Assert.True(first.IsActive);
        Assert.True(first.IsTrusted);
        Assert.Equal("DESK-01", first.DeviceCode);
        Assert.Equal("Desktop", first.DeviceType);

        var conflict = await Assert.ThrowsAsync<AppException>(() => host.SystemAsync(service =>
            service.RegisterDeviceAsync(new RegisterDeviceRequest("DESK-02", "Counter 2", first.MachineFingerprintHash))));
        Assert.Equal("device_fingerprint_conflict", conflict.Code);

        var invalidType = await Assert.ThrowsAsync<AppException>(() => host.SystemAsync(service =>
            service.RegisterDeviceAsync(new RegisterDeviceRequest("DESK-03", "Counter 3", "other-fingerprint", "Kiosk"))));
        Assert.Equal("device_type_invalid", invalidType.Code);

        var updated = await host.SystemAsync(service => service.RegisterDeviceAsync(new RegisterDeviceRequest(
            "desk-01", "Counter 1 updated", first.MachineFingerprintHash, "Desktop", "Windows 11", "1.1.0", false, "Renamed")));
        Assert.Equal(first.Id, updated.Id);
        Assert.False(updated.IsTrusted);
        Assert.Equal("Counter 1 updated", updated.Name);
        Assert.Single(await host.SystemAsync(service => service.GetDevicesAsync()));

        var revoked = await host.SystemAsync(service => service.RevokeDeviceAsync(first.Id));
        Assert.False(revoked.IsActive);
        Assert.NotNull(revoked.RevokedAtUtc);

        var replacement = await host.SystemAsync(service => service.RegisterDeviceAsync(new RegisterDeviceRequest(
            "desk-02", "Replacement", first.MachineFingerprintHash, "Desktop", IsTrusted: true)));
        Assert.NotEqual(first.Id, replacement.Id);
        Assert.True(replacement.IsActive);
        var devices = await host.SystemAsync(service => service.GetDevicesAsync());
        Assert.Equal(2, devices.Count);
        Assert.Single(devices, item => item.IsActive);

        await using var db = host.CreateContext();
        Assert.Equal(4, await db.AuditLogs.CountAsync(item => item.EntityType == "DeviceRegistration"));
    }

    [Fact]
    public async Task Notification_logs_create_list_filter_and_mark_read_with_audit()
    {
        await using var host = await PosTestHost.CreateAsync();
        var unsupported = await Assert.ThrowsAsync<AppException>(() => host.SystemAsync(service =>
            service.CreateNotificationAsync(new CreateNotificationRequest("owner", "Test", Channel: "Sms"))));
        Assert.Equal("notification_channel_unsupported", unsupported.Code);

        var first = await host.SystemAsync(service => service.CreateNotificationAsync(new CreateNotificationRequest(
            "owner", "Low stock: Product A", "Low stock", "LOW_STOCK", "InApp")));
        var second = await host.SystemAsync(service => service.CreateNotificationAsync(new CreateNotificationRequest(
            "owner", "Batch expiring soon", "Expiry", "EXPIRY", "InApp")));
        Assert.Equal("Sent", first.Status);
        Assert.NotNull(first.SentAtUtc);

        var all = await host.SystemAsync(service => service.GetNotificationsAsync());
        Assert.Equal(2, all.Count);
        Assert.Equal(second.Id, all[0].Id);
        Assert.Equal(2, (await host.SystemAsync(service => service.GetNotificationsAsync(unreadOnly: true))).Count);

        var read = await host.SystemAsync(service => service.MarkNotificationReadAsync(first.Id));
        Assert.Equal("Read", read.Status);
        Assert.NotNull(read.ReadAtUtc);
        Assert.Single(await host.SystemAsync(service => service.GetNotificationsAsync(unreadOnly: true)));
        Assert.Equal(2, (await host.SystemAsync(service => service.GetNotificationsAsync())).Count);

        var missing = await Assert.ThrowsAsync<AppException>(() => host.SystemAsync(service => service.MarkNotificationReadAsync(Guid.NewGuid())));
        Assert.Equal("not_found", missing.Code);

        await using var db = host.CreateContext();
        Assert.Equal(3, await db.AuditLogs.CountAsync(item => item.EntityType == "NotificationLog"));
    }

    [Fact]
    public async Task Localized_resources_are_upserted_filtered_and_deactivated_with_audit()
    {
        await using var host = await PosTestHost.CreateAsync();
        var invalidLanguage = await Assert.ThrowsAsync<AppException>(() => host.SystemAsync(service =>
            service.SaveLocalizedResourceAsync(new SaveLocalizedResourceRequest("xx", "Common", "Pos.Title", "Nope"))));
        Assert.Equal("localization_language_invalid", invalidLanguage.Code);

        var invalidResource = await Assert.ThrowsAsync<AppException>(() => host.SystemAsync(service =>
            service.SaveLocalizedResourceAsync(new SaveLocalizedResourceRequest("en", "Common", " ", "Nope"))));
        Assert.Equal("localization_resource_invalid", invalidResource.Code);

        var created = await host.SystemAsync(service =>
            service.SaveLocalizedResourceAsync(new SaveLocalizedResourceRequest("en", "Common", "Pos.Title", "Checkout", "Front counter")));
        Assert.Equal("Checkout", created.Value);
        Assert.True(created.IsActive);
        Assert.Equal("Checkout", Assert.Single(await host.SystemAsync(service => service.GetActiveLocalizedResourcesAsync())).Value);

        var updated = await host.SystemAsync(service =>
            service.SaveLocalizedResourceAsync(new SaveLocalizedResourceRequest("en", "Common", "Pos.Title", "Checkout updated", "Updated", false)));
        Assert.Equal(created.Id, updated.Id);
        Assert.False(updated.IsActive);
        Assert.Equal("Checkout updated", updated.Value);
        Assert.Empty(await host.SystemAsync(service => service.GetActiveLocalizedResourcesAsync()));
        Assert.Single(await host.SystemAsync(service => service.GetLocalizedResourcesAsync()));

        await host.SystemAsync(service =>
            service.SaveLocalizedResourceAsync(new SaveLocalizedResourceRequest("ur", "Common", "Pos.Title", "فروخت")));
        var active = await host.SystemAsync(service => service.GetActiveLocalizedResourcesAsync());
        Assert.Single(active);
        Assert.Equal("ur", active[0].LanguageCode);

        await using var db = host.CreateContext();
        Assert.Equal(3, await db.AuditLogs.CountAsync(item => item.EntityType == "LocalizedResource"));
    }
}
