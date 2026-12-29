using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Persistence;

internal static class SystemConfiguration
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<NotificationLog>(e =>
        {
            e.ToTable("NotificationLogs");
            e.HasKey(x => x.Id);
            e.Enum(x => x.Channel, 16);
            e.OptionalText(x => x.TemplateCode, 64);
            e.Text(x => x.Recipient, 256);
            e.OptionalText(x => x.Subject, 200);
            e.Text(x => x.Body, 4000);
            e.Enum(x => x.Status, 16);
            e.NullableEnum(x => x.RelatedDocumentType, 32);
            e.OptionalText(x => x.Error, 1000);
            e.HasIndex(x => new { x.StoreId, x.CreatedAtUtc });
            e.HasIndex(x => new { x.UserId, x.Status });
            e.HasIndex(x => new { x.Status, x.CreatedAtUtc });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(User), x => x.UserId);
        });

        b.Entity<BackupHistory>(e =>
        {
            e.ToTable("BackupHistories");
            e.HasKey(x => x.Id);
            e.Enum(x => x.BackupType, 24);
            e.Text(x => x.FileName, 256);
            e.Text(x => x.RelativePath, 512);
            e.Property(x => x.SizeBytes).HasDefaultValue(0L);
            e.Text(x => x.Sha256, 64).HasDefaultValue(string.Empty);
            e.Enum(x => x.Status, 16);
            e.OptionalText(x => x.Error, 1000);
            e.HasIndex(x => new { x.StoreId, x.StartedAtUtc });
            e.HasIndex(x => x.Status);
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(User), x => x.CreatedByUserId);
        });

        b.Entity<SyncQueue>(e =>
        {
            e.ToTable("SyncQueue", t =>
                t.HasCheckConstraint("CK_SyncQueue_NonNegative", "\"AttemptCount\" >= 0 AND \"Version\" >= 1"));
            e.HasKey(x => x.Id);
            e.Text(x => x.EntityType, 128);
            e.Enum(x => x.Operation, 16);
            e.OptionalText(x => x.PayloadJson, 16000);
            e.OptionalText(x => x.PayloadHash, 64);
            e.Enum(x => x.Status, 16);
            e.Property(x => x.AttemptCount).HasDefaultValue(0);
            e.OptionalText(x => x.LastError, 1000);
            e.HasIndex(x => new { x.EntityType, x.EntityId, x.Version }).IsUnique();
            e.HasIndex(x => new { x.Status, x.NextAttemptAtUtc });
            e.HasIndex(x => new { x.StoreId, x.OccurredAtUtc });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(DeviceRegistration), x => x.DeviceRegistrationId);
        });

        b.Entity<SyncHistory>(e =>
        {
            e.ToTable("SyncHistories", t =>
                t.HasCheckConstraint("CK_SyncHistory_NonNegative", "\"RecordsProcessed\" >= 0 AND \"ConflictCount\" >= 0"));
            e.HasKey(x => x.Id);
            e.Enum(x => x.Direction, 16);
            e.Enum(x => x.Status, 16);
            e.Property(x => x.RecordsProcessed).HasDefaultValue(0);
            e.Property(x => x.ConflictCount).HasDefaultValue(0);
            e.OptionalText(x => x.CheckpointToken, 512);
            e.OptionalText(x => x.Error, 1000);
            e.HasIndex(x => new { x.StoreId, x.StartedAtUtc });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(DeviceRegistration), x => x.DeviceRegistrationId);
        });

        b.Entity<SyncConflict>(e =>
        {
            e.ToTable("SyncConflicts");
            e.HasKey(x => x.Id);
            e.Text(x => x.EntityType, 128);
            e.Text(x => x.LocalPayloadJson, 16000);
            e.Text(x => x.RemotePayloadJson, 16000);
            e.Text(x => x.ConflictType, 32);
            e.Enum(x => x.Resolution, 16);
            e.OptionalText(x => x.ResolutionNotes, 1000);
            e.HasIndex(x => new { x.StoreId, x.Resolution });
            e.HasIndex(x => new { x.EntityType, x.EntityId });
            e.HasIndex(x => x.ResolvedByUserId);
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(User), x => x.ResolvedByUserId);
        });

        b.Entity<DeviceRegistration>(e =>
        {
            e.ToTable("DeviceRegistrations");
            e.HasKey(x => x.Id);
            e.Text(x => x.DeviceCode, 32);
            e.Text(x => x.Name, 128);
            e.Enum(x => x.DeviceType, 16);
            e.OptionalText(x => x.OperatingSystem, 64);
            e.Text(x => x.MachineFingerprintHash, 128);
            e.OptionalText(x => x.AppVersion, 32);
            e.Property(x => x.IsTrusted).HasDefaultValue(false);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.OptionalText(x => x.Notes, 1000);
            e.HasIndex(x => new { x.StoreId, x.DeviceCode }).IsUnique();
            e.HasIndex(x => x.MachineFingerprintHash).IsUnique().HasFilter("\"IsActive\" = 1")
                .HasDatabaseName("UX_DeviceRegistrations_ActiveFingerprint");
            e.HasIndex(x => new { x.StoreId, x.BranchId });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(User), x => x.RegisteredByUserId);
        });

        b.Entity<PrintJob>(e =>
        {
            e.ToTable("PrintJobs", t =>
                t.HasCheckConstraint("CK_PrintJobs_CopiesRange", "\"Copies\" BETWEEN 1 AND 10"));
            e.HasKey(x => x.Id);
            e.Enum(x => x.DocumentType, 32);
            e.Text(x => x.DocumentNumberSnapshot, 40);
            e.Text(x => x.LanguageCode, 8);
            e.OptionalText(x => x.PrinterName, 128);
            e.Property(x => x.Copies).HasDefaultValue(1);
            e.Text(x => x.Payload, 16000);
            e.Enum(x => x.Status, 16);
            e.Property(x => x.AttemptCount).HasDefaultValue(0);
            e.OptionalText(x => x.LastError, 1000);
            e.HasIndex(x => new { x.DeviceRegistrationId, x.Status, x.CreatedAtUtc });
            e.HasIndex(x => new { x.DocumentType, x.DocumentId });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(DeviceRegistration), x => x.DeviceRegistrationId);
            e.HasFk(typeof(ReceiptTemplate), x => x.ReceiptTemplateId);
            e.HasFk(typeof(Language), x => x.LanguageCode);
        });

        b.Entity<NumberSequence>(e =>
        {
            e.ToTable("NumberSequences", t =>
            {
                t.HasCheckConstraint("CK_NumberSequences_NextNumberPositive", "\"NextNumber\" >= 1");
                t.HasCheckConstraint("CK_NumberSequences_PaddingRange", "\"PaddingLength\" BETWEEN 1 AND 12");
            });
            e.HasKey(x => x.Id);
            e.Enum(x => x.DocumentType, 32);
            e.Text(x => x.SeriesCode, 16).HasDefaultValue("DEFAULT");
            e.Text(x => x.PeriodKey, 16).HasDefaultValue(string.Empty);
            e.Text(x => x.Prefix, 16).HasDefaultValue(string.Empty);
            e.Property(x => x.NextNumber).HasDefaultValue(1L);
            e.Property(x => x.PaddingLength).HasDefaultValue(6);
            e.Enum(x => x.ResetPolicy, 16);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.RowVersion).HasDefaultValue(1L);
            e.HasIndex(x => new { x.BranchId, x.DocumentType, x.SeriesCode, x.PeriodKey }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.DocumentType });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Branch), x => x.BranchId);
        });

        b.Entity<IdempotencyKey>(e =>
        {
            e.ToTable("IdempotencyKeys");
            e.HasKey(x => x.Id);
            e.Text(x => x.IdempotencyKeyValue, 128);
            e.Text(x => x.Operation, 128);
            e.Text(x => x.RequestHash, 64);
            e.Enum(x => x.Status, 16);
            e.OptionalText(x => x.ResourceType, 64);
            e.OptionalText(x => x.ResponseBody, 16000);
            e.HasIndex(x => new { x.StoreId, x.Operation, x.IdempotencyKeyValue }).IsUnique();
            e.HasIndex(x => new { x.Status, x.ExpiresAtUtc });
            e.HasFk(typeof(Store), x => x.StoreId);
        });
    }
}
