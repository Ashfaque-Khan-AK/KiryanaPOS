using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Domain.Core;

/// <summary>The retail business (tenant). One store is supported initially; the model is multi-store ready.</summary>
public sealed class Store : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? LegalName { get; set; }
    public string? Ntn { get; set; }
    public string? Strn { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? Province { get; set; }
    public string CurrencyCode { get; set; } = "PKR";
    public string TimeZoneId { get; set; } = "Asia/Karachi";
    public string DefaultLanguageCode { get; set; } = "en";
    public bool IsActive { get; set; } = true;
}

/// <summary>A physical shop or warehouse. Inventory and cash sessions are scoped to a branch.</summary>
public sealed class Branch : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? Province { get; set; }
    public string? Phone { get; set; }
    public bool IsHeadOffice { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Supported UI/receipt languages. Code is the natural primary key (en, ur, sd).</summary>
public sealed class Language
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NativeName { get; set; } = string.Empty;
    public TextDirection Direction { get; set; } = TextDirection.Ltr;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>Store-defined override of a UI, validation, or receipt string for a language.</summary>
public sealed class LocalizedResource : AuditableEntity
{
    public Guid StoreId { get; set; }
    public string LanguageCode { get; set; } = string.Empty;
    public string ResourceNamespace { get; set; } = "Common";
    public string ResourceKey { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>A multilingual receipt/invoice layout. TemplateBody is JSON interpreted by the print renderer.</summary>
public sealed class ReceiptTemplate : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ReceiptDocumentType DocumentType { get; set; }
    public string LanguageCode { get; set; } = "en";
    public int PaperWidthMm { get; set; } = 80;
    public string TemplateBody { get; set; } = "{}";
    public string? HeaderText { get; set; }
    public string? FooterText { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>A POS operator. PasswordHash contains a salted, slow, self-describing hash; never plaintext.</summary>
public sealed class User : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public Guid? HomeBranchId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string NormalizedUserName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public string? PinHash { get; set; }
    public Guid SecurityStamp { get; set; } = Guid.CreateVersion7();
    public bool IsActive { get; set; } = true;
    public bool IsLocked { get; set; }
    public int FailedAccessCount { get; set; }
    public DateTimeOffset? LockoutEndUtc { get; set; }
    public DateTimeOffset? LastLoginAtUtc { get; set; }
    public bool MustChangePassword { get; set; }
    public int MaximumDiscountPercent { get; set; }
}

/// <summary>A named collection of permissions assigned to users (Owner, Manager, Cashier, etc.).</summary>
public sealed class Role : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsSystemRole { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Atomic permission catalog shared by all stores (for example sales.discount.apply).</summary>
public sealed class Permission : Entity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class UserRole : Entity
{
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? AssignedByUserId { get; set; }
}

public sealed class RolePermission : Entity
{
    public Guid RoleId { get; set; }
    public Guid PermissionId { get; set; }
    public DateTimeOffset GrantedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid? GrantedByUserId { get; set; }
}

/// <summary>Per-user grant or denial layered over the user's role permissions.</summary>
public sealed class UserPermissionOverride : Entity
{
    public Guid UserId { get; set; }
    public Guid PermissionId { get; set; }
    public bool IsGranted { get; set; }
    public Guid? ChangedByUserId { get; set; }
    public DateTimeOffset ChangedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>A refresh-token session. Only the hash of the refresh token is stored.</summary>
public sealed class UserSession : Entity
{
    public Guid UserId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? DeviceRegistrationId { get; set; }
    public string RefreshTokenHash { get; set; } = string.Empty;
    public Guid TokenFamilyId { get; set; } = Guid.CreateVersion7();
    public DateTimeOffset IssuedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? LastUsedAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? RevokedReason { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public long RowVersion { get; set; } = 1;
}

/// <summary>Append-only security and business audit trail. Never updated or deleted by the application.</summary>
public sealed class AuditLog : Entity
{
    public Guid? StoreId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? DeviceRegistrationId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public Guid? CorrelationId { get; set; }
    public string? HttpMethod { get; set; }
    public string? Path { get; set; }
    public string? IpAddress { get; set; }
    public string Outcome { get; set; } = "Success";
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public string? Details { get; set; }
}

/// <summary>Store or branch scoped configuration key/value pair.</summary>
public sealed class AppSetting : AuditableEntity
{
    public Guid StoreId { get; set; }
    public Guid? BranchId { get; set; }
    public string SettingKey { get; set; } = string.Empty;
    public string? SettingValue { get; set; }
    public string ValueType { get; set; } = "String";
    public string? Description { get; set; }
    public bool IsEditable { get; set; } = true;
}
