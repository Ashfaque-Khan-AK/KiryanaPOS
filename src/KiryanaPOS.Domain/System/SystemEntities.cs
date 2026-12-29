using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Domain.SystemManagement;

public sealed class NotificationLog : Entity
{
    public Guid StoreId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? UserId { get; set; }
    public NotificationChannel Channel { get; set; } = NotificationChannel.InApp;
    public string? TemplateCode { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public string Body { get; set; } = string.Empty;
    public NotificationStatus Status { get; set; } = NotificationStatus.Pending;
    public DocumentType? RelatedDocumentType { get; set; }
    public Guid? RelatedDocumentId { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? SentAtUtc { get; set; }
    public DateTimeOffset? ReadAtUtc { get; set; }
}

public sealed class BackupHistory : Entity
{
    public Guid StoreId { get; set; }
    public BackupType BackupType { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public BackupStatus Status { get; set; } = BackupStatus.Started;
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public string? Error { get; set; }
}

/// <summary>Outbox of local changes waiting for a future cloud sync service.</summary>
public sealed class SyncQueue : Entity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? DeviceRegistrationId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public SyncOperation Operation { get; set; }
    public long Version { get; set; }
    public string? PayloadJson { get; set; }
    public string? PayloadHash { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public SyncQueueStatus Status { get; set; } = SyncQueueStatus.Pending;
    public int AttemptCount { get; set; }
    public DateTimeOffset? NextAttemptAtUtc { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset? SyncedAtUtc { get; set; }
}

public sealed class SyncHistory : Entity
{
    public Guid StoreId { get; set; }
    public Guid? DeviceRegistrationId { get; set; }
    public SyncDirection Direction { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public SyncRunStatus Status { get; set; } = SyncRunStatus.Succeeded;
    public int RecordsProcessed { get; set; }
    public int ConflictCount { get; set; }
    public string? CheckpointToken { get; set; }
    public string? Error { get; set; }
}

/// <summary>Explicit conflict record for future synchronization; never silently overwrite financial data.</summary>
public sealed class SyncConflict : Entity
{
    public Guid StoreId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public long LocalVersion { get; set; }
    public long RemoteVersion { get; set; }
    public string LocalPayloadJson { get; set; } = "{}";
    public string RemotePayloadJson { get; set; } = "{}";
    public string ConflictType { get; set; } = string.Empty;
    public SyncConflictResolution Resolution { get; set; } = SyncConflictResolution.Unresolved;
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public Guid? ResolvedByUserId { get; set; }
    public string? ResolutionNotes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>A registered computer or peripheral. Device codes identify LAN terminals and print targets.</summary>
public sealed class DeviceRegistration : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid? BranchId { get; set; }
    public string DeviceCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DeviceType DeviceType { get; set; } = DeviceType.Desktop;
    public string? OperatingSystem { get; set; }
    public string MachineFingerprintHash { get; set; } = string.Empty;
    public string? AppVersion { get; set; }
    public DateTimeOffset RegisteredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? RegisteredByUserId { get; set; }
    public DateTimeOffset? LastSeenAtUtc { get; set; }
    public bool IsTrusted { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Durable print queue item; payload is the rendered receipt/invoice content.</summary>
public sealed class PrintJob : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? DeviceRegistrationId { get; set; }
    public Guid? ReceiptTemplateId { get; set; }
    public ReceiptDocumentType DocumentType { get; set; }
    public Guid DocumentId { get; set; }
    public string DocumentNumberSnapshot { get; set; } = string.Empty;
    public string LanguageCode { get; set; } = "en";
    public string? PrinterName { get; set; }
    public int Copies { get; set; } = 1;
    public string Payload { get; set; } = string.Empty;
    public PrintJobStatus Status { get; set; } = PrintJobStatus.Pending;
    public int AttemptCount { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset? PrintedAtUtc { get; set; }
}

/// <summary>
/// Race-free document numbering per branch, document type, series and period.
/// NextNumber is the next value to allocate; allocation increments it inside the business transaction.
/// </summary>
public sealed class NumberSequence : Entity
{
    public Guid StoreId { get; set; }
    public Guid BranchId { get; set; }
    public DocumentType DocumentType { get; set; }
    public string SeriesCode { get; set; } = "DEFAULT";
    public string PeriodKey { get; set; } = string.Empty;
    public string Prefix { get; set; } = string.Empty;
    public long NextNumber { get; set; } = 1;
    public int PaddingLength { get; set; } = 6;
    public SequenceResetPolicy ResetPolicy { get; set; } = SequenceResetPolicy.Never;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public long RowVersion { get; set; } = 1;
}

/// <summary>Stores the result of an idempotent command so a retried LAN request is not posted twice.</summary>
public sealed class IdempotencyKey : Entity
{
    public Guid StoreId { get; set; }
    public string IdempotencyKeyValue { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public IdempotencyStatus Status { get; set; } = IdempotencyStatus.InProgress;
    public string? ResourceType { get; set; }
    public Guid? ResourceId { get; set; }
    public int? ResponseStatusCode { get; set; }
    public string? ResponseBody { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
}
