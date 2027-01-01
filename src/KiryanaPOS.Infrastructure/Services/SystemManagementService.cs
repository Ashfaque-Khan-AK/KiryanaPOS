using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.System;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.SystemManagement;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

/// <summary>
/// Local device enrollment/attribution and durable in-app notification logs. External delivery
/// channels are intentionally not claimed as delivered; only InApp notifications are created.
/// </summary>
public sealed class SystemManagementService : ISystemManagementService
{
    private readonly KiryanaDbContext _db;

    public SystemManagementService(KiryanaDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<DeviceRegistrationDto>> GetDevicesAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "settings.manage", cancellationToken);
        return await _db.DeviceRegistrations
            .Where(item => item.StoreId == context.Store.Id)
            .OrderByDescending(item => item.IsActive)
            .ThenBy(item => item.Name)
            .ThenBy(item => item.Id)
            .Select(item => ToDto(item))
            .ToListAsync(cancellationToken);
    }

    public async Task<DeviceRegistrationDto> RegisterDeviceAsync(
        RegisterDeviceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "settings.manage", cancellationToken);
        var code = (request.DeviceCode ?? string.Empty).Trim().ToUpperInvariant();
        var name = (request.Name ?? string.Empty).Trim();
        var fingerprint = (request.MachineFingerprintHash ?? string.Empty).Trim().ToLowerInvariant();
        var operatingSystem = Clean(request.OperatingSystem);
        var appVersion = Clean(request.AppVersion);
        var notes = Clean(request.Notes);
        var typeText = string.IsNullOrWhiteSpace(request.DeviceType) ? DeviceType.Desktop.ToString() : request.DeviceType.Trim();
        if (!Enum.TryParse<DeviceType>(typeText, ignoreCase: true, out var deviceType))
        {
            throw AppException.Validation("device_type_invalid", "Device type must be Desktop, Mobile or Printer.");
        }

        if (code.Length is < 1 or > 32 || name.Length is < 1 or > 128 || fingerprint.Length is < 1 or > 128
            || operatingSystem?.Length > 64 || appVersion?.Length > 32 || notes?.Length > 1000)
        {
            throw AppException.Validation("device_invalid", "Device code, name, fingerprint or metadata is invalid or too long.");
        }

        var existing = await _db.DeviceRegistrations.FirstOrDefaultAsync(
            item => item.StoreId == context.Store.Id && item.DeviceCode == code,
            cancellationToken);
        var conflictingFingerprint = await _db.DeviceRegistrations.AnyAsync(
            item => item.StoreId == context.Store.Id && item.MachineFingerprintHash == fingerprint
                    && item.IsActive && item.Id != (existing == null ? Guid.Empty : existing.Id),
            cancellationToken);
        if (conflictingFingerprint)
        {
            throw AppException.Conflict("device_fingerprint_conflict", "An active device with this machine fingerprint is already registered.");
        }

        var now = DateTimeOffset.UtcNow;
        var entity = existing ?? new DeviceRegistration
        {
            StoreId = context.Store.Id,
            DeviceCode = code,
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id
        };
        entity.BranchId = context.Branch.Id;
        entity.Name = name;
        entity.DeviceType = deviceType;
        entity.OperatingSystem = operatingSystem;
        entity.MachineFingerprintHash = fingerprint;
        entity.AppVersion = appVersion;
        entity.RegisteredAtUtc = now;
        entity.RegisteredByUserId = context.Operator.Id;
        entity.IsTrusted = request.IsTrusted;
        entity.IsActive = true;
        entity.RevokedAtUtc = null;
        entity.Notes = notes;
        entity.UpdatedAtUtc = now;
        entity.UpdatedByUserId = context.Operator.Id;
        if (existing is null)
        {
            _db.DeviceRegistrations.Add(entity);
        }

        PostingSupport.AddAudit(
            _db,
            context,
            existing is null ? "device.registered" : "device.updated",
            nameof(DeviceRegistration),
            entity.Id,
            $"{entity.DeviceCode} · {entity.Name} · type={entity.DeviceType} · trusted={entity.IsTrusted}");
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<DeviceRegistrationDto> RevokeDeviceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "settings.manage", cancellationToken);
        var device = await _db.DeviceRegistrations.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.NotFound("Device registration was not found.");
        if (device.IsActive)
        {
            var now = DateTimeOffset.UtcNow;
            device.IsActive = false;
            device.RevokedAtUtc = now;
            device.UpdatedAtUtc = now;
            device.UpdatedByUserId = context.Operator.Id;
            PostingSupport.AddAudit(_db, context, "device.revoked", nameof(DeviceRegistration), device.Id, device.DeviceCode);
            await _db.SaveChangesAsync(cancellationToken);
        }

        return ToDto(device);
    }

    public async Task<IReadOnlyList<NotificationLogDto>> GetNotificationsAsync(
        int limit = 100,
        bool unreadOnly = false,
        CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "auth.session", cancellationToken);
        var boundedLimit = Math.Clamp(limit, 1, 200);
        var query = _db.NotificationLogs
            .Where(item => item.StoreId == context.Store.Id && item.UserId == context.Operator.Id);
        if (unreadOnly)
        {
            query = query.Where(item => item.Status != NotificationStatus.Read);
        }

        return await query
            .OrderByDescending(item => item.CreatedAtUtc)
            .ThenByDescending(item => item.Id)
            .Take(boundedLimit)
            .Select(item => ToDto(item))
            .ToListAsync(cancellationToken);
    }

    public async Task<NotificationLogDto> CreateNotificationAsync(
        CreateNotificationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "settings.manage", cancellationToken);
        var channelText = string.IsNullOrWhiteSpace(request.Channel) ? NotificationChannel.InApp.ToString() : request.Channel.Trim();
        if (!Enum.TryParse<NotificationChannel>(channelText, ignoreCase: true, out var channel)
            || channel != NotificationChannel.InApp)
        {
            throw AppException.Validation("notification_channel_unsupported", "Only durable in-app notifications are supported in this release.");
        }

        var recipient = (request.Recipient ?? string.Empty).Trim();
        var body = (request.Body ?? string.Empty).Trim();
        var subject = Clean(request.Subject);
        var templateCode = Clean(request.TemplateCode)?.ToUpperInvariant();
        if (recipient.Length is < 1 or > 256 || body.Length is < 1 or > 4000
            || subject?.Length > 200 || templateCode?.Length > 64)
        {
            throw AppException.Validation("notification_invalid", "Notification recipient and body are required and must fit field limits.");
        }

        DocumentType? relatedType = null;
        if (!string.IsNullOrWhiteSpace(request.RelatedDocumentType))
        {
            if (!Enum.TryParse<DocumentType>(request.RelatedDocumentType.Trim(), ignoreCase: true, out var parsedType))
            {
                throw AppException.Validation("notification_document_type_invalid", "Related document type is invalid.");
            }

            relatedType = parsedType;
        }

        var now = DateTimeOffset.UtcNow;
        var entity = new NotificationLog
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            UserId = context.Operator.Id,
            Channel = channel,
            TemplateCode = templateCode,
            Recipient = recipient,
            Subject = subject,
            Body = body,
            Status = NotificationStatus.Sent,
            RelatedDocumentType = relatedType,
            RelatedDocumentId = request.RelatedDocumentId,
            CreatedAtUtc = now,
            SentAtUtc = now
        };
        _db.NotificationLogs.Add(entity);
        PostingSupport.AddAudit(
            _db,
            context,
            "notification.created",
            nameof(NotificationLog),
            entity.Id,
            $"{entity.Channel} · {entity.Subject ?? entity.TemplateCode ?? "notification"}");
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<NotificationLogDto> MarkNotificationReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "auth.session", cancellationToken);
        var notification = await _db.NotificationLogs.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id && item.UserId == context.Operator.Id,
            cancellationToken) ?? throw AppException.NotFound("Notification was not found.");
        if (notification.Status != NotificationStatus.Read)
        {
            notification.Status = NotificationStatus.Read;
            notification.ReadAtUtc = DateTimeOffset.UtcNow;
            PostingSupport.AddAudit(_db, context, "notification.read", nameof(NotificationLog), notification.Id, null);
            await _db.SaveChangesAsync(cancellationToken);
        }

        return ToDto(notification);
    }

    public async Task<IReadOnlyList<LocalizedResourceDto>> GetLocalizedResourcesAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "settings.manage", cancellationToken);
        return await _db.LocalizedResources
            .Where(item => item.StoreId == context.Store.Id)
            .OrderBy(item => item.LanguageCode)
            .ThenBy(item => item.ResourceKey)
            .Select(item => ToDto(item))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LocalizedResourceDto>> GetActiveLocalizedResourcesAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "auth.session", cancellationToken);
        return await _db.LocalizedResources
            .Where(item => item.StoreId == context.Store.Id && item.IsActive)
            .OrderBy(item => item.LanguageCode)
            .ThenBy(item => item.ResourceKey)
            .Select(item => ToDto(item))
            .ToListAsync(cancellationToken);
    }

    public async Task<LocalizedResourceDto> SaveLocalizedResourceAsync(
        SaveLocalizedResourceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "settings.manage", cancellationToken);
        var languageCode = (request.LanguageCode ?? string.Empty).Trim().ToLowerInvariant();
        var resourceNamespace = string.IsNullOrWhiteSpace(request.ResourceNamespace) ? "Common" : request.ResourceNamespace.Trim();
        var resourceKey = (request.ResourceKey ?? string.Empty).Trim();
        var value = (request.Value ?? string.Empty).Trim();
        var description = Clean(request.Description);
        if (languageCode.Length == 0
            || !await _db.Languages.AnyAsync(item => item.Code == languageCode, cancellationToken))
        {
            throw AppException.Validation("localization_language_invalid", "Select a configured language code.");
        }

        if (resourceNamespace.Length is < 1 or > 64 || resourceKey.Length is < 1 or > 200
            || value.Length is < 1 or > 4000 || description?.Length > 512)
        {
            throw AppException.Validation("localization_resource_invalid", "Resource namespace, key and value are required and must fit field limits.");
        }

        var existing = await _db.LocalizedResources.FirstOrDefaultAsync(
            item => item.StoreId == context.Store.Id
                    && item.LanguageCode == languageCode
                    && item.ResourceNamespace == resourceNamespace
                    && item.ResourceKey == resourceKey,
            cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var entity = existing ?? new LocalizedResource
        {
            StoreId = context.Store.Id,
            LanguageCode = languageCode,
            ResourceNamespace = resourceNamespace,
            ResourceKey = resourceKey,
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id
        };
        entity.Value = value;
        entity.Description = description;
        entity.IsActive = request.IsActive;
        entity.UpdatedAtUtc = now;
        entity.UpdatedByUserId = context.Operator.Id;
        if (existing is null)
        {
            _db.LocalizedResources.Add(entity);
        }

        PostingSupport.AddAudit(
            _db,
            context,
            "localization.saved",
            nameof(LocalizedResource),
            entity.Id,
            $"{entity.LanguageCode} · {entity.ResourceKey} · active={entity.IsActive}");
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DeviceRegistrationDto ToDto(DeviceRegistration item) => new(
        item.Id,
        item.BranchId,
        item.DeviceCode,
        item.Name,
        item.DeviceType.ToString(),
        item.OperatingSystem,
        item.MachineFingerprintHash,
        item.AppVersion,
        item.RegisteredAtUtc,
        item.LastSeenAtUtc,
        item.IsTrusted,
        item.IsActive,
        item.RevokedAtUtc,
        item.Notes);

    private static NotificationLogDto ToDto(NotificationLog item) => new(
        item.Id,
        item.Channel.ToString(),
        item.TemplateCode,
        item.Recipient,
        item.Subject,
        item.Body,
        item.Status.ToString(),
        item.RelatedDocumentType?.ToString(),
        item.RelatedDocumentId,
        item.Error,
        item.CreatedAtUtc,
        item.SentAtUtc,
        item.ReadAtUtc);

    private static LocalizedResourceDto ToDto(LocalizedResource item) => new(
        item.Id,
        item.LanguageCode,
        item.ResourceNamespace,
        item.ResourceKey,
        item.Value,
        item.Description,
        item.IsActive);
}
