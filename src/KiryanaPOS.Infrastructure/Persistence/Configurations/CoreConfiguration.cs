using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Persistence;

internal static class CoreConfiguration
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<Language>(e =>
        {
            e.ToTable("Languages");
            e.HasKey(x => x.Code);
            e.Text(x => x.Code, 8);
            e.Text(x => x.Name, 64);
            e.Text(x => x.NativeName, 64);
            e.Enum(x => x.Direction, 8);
            e.HasData(
                new Language { Code = "en", Name = "English", NativeName = "English", Direction = TextDirection.Ltr, SortOrder = 1 },
                new Language { Code = "ur", Name = "Urdu", NativeName = "اردو", Direction = TextDirection.Rtl, SortOrder = 2 },
                new Language { Code = "sd", Name = "Sindhi", NativeName = "سنڌي", Direction = TextDirection.Rtl, SortOrder = 3 });
        });

        b.Entity<Store>(e =>
        {
            e.ToTable("Stores");
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 32);
            e.Text(x => x.Name, 200);
            e.OptionalText(x => x.LegalName, 200);
            e.OptionalText(x => x.Ntn, 20);
            e.OptionalText(x => x.Strn, 20);
            e.OptionalText(x => x.Phone, 32);
            e.OptionalText(x => x.Email, 256);
            e.OptionalText(x => x.AddressLine1, 256);
            e.OptionalText(x => x.AddressLine2, 256);
            e.OptionalText(x => x.City, 100);
            e.OptionalText(x => x.Province, 100);
            e.Text(x => x.CurrencyCode, 3).HasDefaultValue("PKR");
            e.Text(x => x.TimeZoneId, 64).HasDefaultValue("Asia/Karachi");
            e.Text(x => x.DefaultLanguageCode, 8).HasDefaultValue("en");
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.DefaultLanguageCode);
            e.HasFk(typeof(Language), x => x.DefaultLanguageCode);
        });

        b.Entity<Branch>(e =>
        {
            e.ToTable("Branches");
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 16);
            e.Text(x => x.Name, 128);
            e.OptionalText(x => x.AddressLine1, 256);
            e.OptionalText(x => x.AddressLine2, 256);
            e.OptionalText(x => x.City, 100);
            e.OptionalText(x => x.Province, 100);
            e.OptionalText(x => x.Phone, 32);
            e.Property(x => x.IsHeadOffice).HasDefaultValue(false);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.HasIndex(x => new { x.StoreId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.IsActive });
            e.HasIndex(x => x.StoreId).IsUnique().HasFilter("\"IsHeadOffice\" = 1 AND \"IsDeleted\" = 0")
                .HasDatabaseName("UX_Branches_OneHeadOfficePerStore");
            e.HasFk(typeof(Store), x => x.StoreId);
        });

        b.Entity<LocalizedResource>(e =>
        {
            e.ToTable("LocalizedResources");
            e.HasKey(x => x.Id);
            e.Text(x => x.ResourceNamespace, 64);
            e.Text(x => x.ResourceKey, 200);
            e.Text(x => x.Value, 4000);
            e.OptionalText(x => x.Description, 512);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => new { x.StoreId, x.LanguageCode, x.ResourceNamespace, x.ResourceKey }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.LanguageCode });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Language), x => x.LanguageCode);
        });

        b.Entity<ReceiptTemplate>(e =>
        {
            e.ToTable("ReceiptTemplates", t =>
                t.HasCheckConstraint("CK_ReceiptTemplates_PaperWidthMm", "\"PaperWidthMm\" IN (58, 80)"));
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 32);
            e.Text(x => x.Name, 128);
            e.Enum(x => x.DocumentType);
            e.Text(x => x.LanguageCode, 8);
            e.Property(x => x.PaperWidthMm).HasDefaultValue(80);
            e.Text(x => x.TemplateBody, 16000).HasDefaultValue("{}");
            e.OptionalText(x => x.HeaderText, 1000);
            e.OptionalText(x => x.FooterText, 1000);
            e.Property(x => x.IsDefault).HasDefaultValue(false);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.HasIndex(x => new { x.StoreId, x.Code, x.LanguageCode }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.DocumentType, x.LanguageCode }).IsUnique()
                .HasFilter("\"IsDefault\" = 1 AND \"IsDeleted\" = 0")
                .HasDatabaseName("UX_ReceiptTemplates_Default");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Language), x => x.LanguageCode);
        });

        b.Entity<User>(e =>
        {
            e.ToTable("Users", table => table.HasCheckConstraint("CK_Users_MaximumDiscountPercent", "\"MaximumDiscountPercent\" BETWEEN 0 AND 100"));
            e.HasKey(x => x.Id);
            e.Text(x => x.UserName, 64);
            e.Text(x => x.NormalizedUserName, 64);
            e.Text(x => x.FullName, 128);
            e.OptionalText(x => x.Email, 256);
            e.OptionalText(x => x.Phone, 32);
            e.Text(x => x.PasswordHash, 512);
            e.OptionalText(x => x.PinHash, 512);
            e.Property(x => x.SecurityStamp).IsRequired();
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsLocked).HasDefaultValue(false);
            e.Property(x => x.FailedAccessCount).HasDefaultValue(0);
            e.Property(x => x.MustChangePassword).HasDefaultValue(false);
            e.Property(x => x.MaximumDiscountPercent).HasDefaultValue(0);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.HasIndex(x => new { x.StoreId, x.NormalizedUserName }).IsUnique();
            e.HasIndex(x => x.HomeBranchId);
            e.HasIndex(x => new { x.StoreId, x.IsActive, x.IsDeleted });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.HomeBranchId);
        });

        b.Entity<Role>(e =>
        {
            e.ToTable("Roles");
            e.HasKey(x => x.Id);
            e.Text(x => x.Name, 64);
            e.Text(x => x.NormalizedName, 64);
            e.OptionalText(x => x.Description, 512);
            e.Property(x => x.IsSystemRole).HasDefaultValue(false);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.HasIndex(x => new { x.StoreId, x.NormalizedName }).IsUnique();
            e.HasFk(typeof(Store), x => x.StoreId);
        });

        b.Entity<Permission>(e =>
        {
            e.ToTable("Permissions");
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 100);
            e.Text(x => x.Name, 128);
            e.Text(x => x.Module, 64);
            e.OptionalText(x => x.Description, 512);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Module);
        });

        b.Entity<UserRole>(e =>
        {
            e.ToTable("UserRoles");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.UserId, x.RoleId }).IsUnique();
            e.HasIndex(x => x.RoleId);
            e.HasIndex(x => x.AssignedByUserId);
            e.HasFk(typeof(User), x => x.UserId);
            e.HasFk(typeof(Role), x => x.RoleId);
            e.HasFk(typeof(User), x => x.AssignedByUserId);
        });

        b.Entity<RolePermission>(e =>
        {
            e.ToTable("RolePermissions");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.RoleId, x.PermissionId }).IsUnique();
            e.HasIndex(x => x.PermissionId);
            e.HasIndex(x => x.GrantedByUserId);
            e.HasFk(typeof(Role), x => x.RoleId);
            e.HasFk(typeof(Permission), x => x.PermissionId);
            e.HasFk(typeof(User), x => x.GrantedByUserId);
        });

        b.Entity<UserPermissionOverride>(e =>
        {
            e.ToTable("UserPermissionOverrides");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.UserId, x.PermissionId }).IsUnique();
            e.HasIndex(x => x.PermissionId);
            e.HasIndex(x => x.ChangedByUserId);
            e.HasFk(typeof(User), x => x.UserId);
            e.HasFk(typeof(Permission), x => x.PermissionId);
            e.HasFk(typeof(User), x => x.ChangedByUserId);
        });

        b.Entity<UserSession>(e =>
        {
            e.ToTable("UserSessions", t =>
                t.HasCheckConstraint("CK_UserSessions_Expiry", "\"ExpiresAtUtc\" > \"IssuedAtUtc\""));
            e.HasKey(x => x.Id);
            e.Text(x => x.RefreshTokenHash, 128);
            e.OptionalText(x => x.RevokedReason, 256);
            e.OptionalText(x => x.IpAddress, 64);
            e.OptionalText(x => x.UserAgent, 512);
            e.HasIndex(x => x.RefreshTokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.ExpiresAtUtc });
            e.HasIndex(x => x.ExpiresAtUtc);
            e.HasIndex(x => x.DeviceRegistrationId);
            e.HasIndex(x => x.TokenFamilyId);
            e.HasFk(typeof(User), x => x.UserId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(DeviceRegistration), x => x.DeviceRegistrationId);
        });

        b.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs");
            e.HasKey(x => x.Id);
            e.Text(x => x.Action, 64);
            e.Text(x => x.EntityType, 128);
            e.OptionalText(x => x.EntityId, 64);
            e.OptionalText(x => x.HttpMethod, 10);
            e.OptionalText(x => x.Path, 512);
            e.OptionalText(x => x.IpAddress, 64);
            e.Text(x => x.Outcome, 16).HasDefaultValue("Success");
            e.OptionalText(x => x.BeforeJson, 16000);
            e.OptionalText(x => x.AfterJson, 16000);
            e.OptionalText(x => x.Details, 4000);
            e.HasIndex(x => new { x.StoreId, x.OccurredAtUtc });
            e.HasIndex(x => new { x.EntityType, x.EntityId, x.OccurredAtUtc });
            e.HasIndex(x => new { x.UserId, x.OccurredAtUtc });
            e.HasIndex(x => x.CorrelationId);
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(User), x => x.UserId);
            e.HasFk(typeof(DeviceRegistration), x => x.DeviceRegistrationId);
        });

        b.Entity<AppSetting>(e =>
        {
            e.ToTable("AppSettings");
            e.HasKey(x => x.Id);
            e.Text(x => x.SettingKey, 128);
            e.OptionalText(x => x.SettingValue, 4000);
            e.Text(x => x.ValueType, 16).HasDefaultValue("String");
            e.OptionalText(x => x.Description, 512);
            e.Property(x => x.IsEditable).HasDefaultValue(true);
            e.HasIndex(x => new { x.StoreId, x.SettingKey }).IsUnique()
                .HasFilter("\"BranchId\" IS NULL")
                .HasDatabaseName("UX_AppSettings_StoreKey");
            e.HasIndex(x => new { x.StoreId, x.BranchId, x.SettingKey }).IsUnique()
                .HasFilter("\"BranchId\" IS NOT NULL")
                .HasDatabaseName("UX_AppSettings_BranchKey");
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
        });
    }
}
