namespace KiryanaPOS.Contracts.Printing;

public sealed record ReceiptTemplateDto(
    Guid Id,
    string Code,
    string Name,
    string DocumentType,
    string LanguageCode,
    int PaperWidthMm,
    string TemplateBody,
    string? HeaderText,
    string? FooterText,
    bool IsDefault,
    bool IsActive);

public sealed record SaveReceiptTemplateRequest(
    Guid? Id,
    string Code,
    string Name,
    string DocumentType,
    string LanguageCode,
    int PaperWidthMm,
    string TemplateBody,
    string? HeaderText,
    string? FooterText,
    bool IsDefault = false,
    bool IsActive = true);

public sealed record PrintJobDto(
    Guid Id,
    Guid? ReceiptTemplateId,
    Guid? DeviceRegistrationId,
    string DocumentType,
    Guid DocumentId,
    string DocumentNumber,
    string LanguageCode,
    string? PrinterName,
    int Copies,
    string Payload,
    string Status,
    int AttemptCount,
    string? LastError,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? PrintedAtUtc);

public sealed record CreatePrintJobRequest(
    string DocumentType,
    Guid DocumentId,
    Guid? ReceiptTemplateId = null,
    string? LanguageCode = null,
    int Copies = 1,
    string? PrinterName = null,
    Guid? DeviceRegistrationId = null);

public sealed record UpdatePrintJobStatusRequest(
    string Status,
    string? Error = null);
