namespace KiryanaPOS.Contracts.System;

public sealed record DeviceRegistrationDto(
    Guid Id,
    Guid? BranchId,
    string DeviceCode,
    string Name,
    string DeviceType,
    string? OperatingSystem,
    string MachineFingerprintHash,
    string? AppVersion,
    DateTimeOffset RegisteredAtUtc,
    DateTimeOffset? LastSeenAtUtc,
    bool IsTrusted,
    bool IsActive,
    DateTimeOffset? RevokedAtUtc,
    string? Notes);

public sealed record RegisterDeviceRequest(
    string DeviceCode,
    string Name,
    string MachineFingerprintHash,
    string? DeviceType = null,
    string? OperatingSystem = null,
    string? AppVersion = null,
    bool IsTrusted = false,
    string? Notes = null);

public sealed record NotificationLogDto(
    Guid Id,
    string Channel,
    string? TemplateCode,
    string Recipient,
    string? Subject,
    string Body,
    string Status,
    string? RelatedDocumentType,
    Guid? RelatedDocumentId,
    string? Error,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? SentAtUtc,
    DateTimeOffset? ReadAtUtc);

public sealed record CreateNotificationRequest(
    string Recipient,
    string Body,
    string? Subject = null,
    string? TemplateCode = null,
    string? Channel = "InApp",
    string? RelatedDocumentType = null,
    Guid? RelatedDocumentId = null);

public sealed record LocalizedResourceDto(
    Guid Id,
    string LanguageCode,
    string ResourceNamespace,
    string ResourceKey,
    string Value,
    string? Description,
    bool IsActive);

public sealed record SaveLocalizedResourceRequest(
    string LanguageCode,
    string ResourceNamespace,
    string ResourceKey,
    string Value,
    string? Description = null,
    bool IsActive = true);
