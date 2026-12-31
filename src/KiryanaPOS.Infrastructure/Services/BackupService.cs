using System.Security.Cryptography;
using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.SystemManagement;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace KiryanaPOS.Infrastructure.Services;

/// <summary>
/// Creates and verifies consistent SQLite online backups and restores verified snapshots.
/// Restore always captures a pre-restore safety backup first and validates path containment
/// and SHA-256 integrity before touching the live database file.
/// </summary>
public sealed class BackupService : IBackupService
{
    private readonly KiryanaDbContext _db;
    private readonly IConfiguration _configuration;

    public BackupService(KiryanaDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    public async Task<IReadOnlyList<BackupHistoryDto>> GetBackupsAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "backup.manage", cancellationToken);
        return await _db.BackupHistories
            .Where(item => item.StoreId == context.Store.Id)
            .OrderByDescending(item => item.StartedAtUtc)
            .ThenByDescending(item => item.Id)
            .Take(100)
            .Select(item => new BackupHistoryDto(
                item.Id,
                item.BackupType.ToString(),
                item.FileName,
                item.RelativePath,
                item.SizeBytes,
                item.Sha256,
                item.Status.ToString(),
                item.StartedAtUtc,
                item.CompletedAtUtc,
                item.Error))
            .ToListAsync(cancellationToken);
    }

    public async Task<BackupHistoryDto> CreateBackupAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "backup.manage", cancellationToken);
        var history = await CreateBackupCoreAsync(context, BackupType.Manual, cancellationToken);
        return ToDto(history);
    }

    public async Task<BackupRestoreResultDto> RestoreBackupAsync(Guid backupId, CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "backup.manage", cancellationToken);
        var sourceHistory = await _db.BackupHistories.FirstOrDefaultAsync(
            item => item.Id == backupId && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.NotFound("Backup was not found.");
        if (sourceHistory.Status is not (BackupStatus.Verified or BackupStatus.Completed))
        {
            throw AppException.Validation("backup_not_restorable", "Only a verified completed backup can be restored.");
        }

        var databasePath = ResolveDatabasePath();
        var databaseDirectory = Path.GetDirectoryName(databasePath)
            ?? throw AppException.Conflict("backup_unsupported", "The database directory could not be resolved.");
        var backupDirectory = ResolveBackupDirectory(databasePath);
        var sourcePath = ResolveContainedBackupPath(databaseDirectory, backupDirectory, sourceHistory.RelativePath);
        if (!File.Exists(sourcePath))
        {
            throw AppException.Validation("backup_file_missing", "The backup file no longer exists.");
        }

        var actualHash = await ComputeSha256Async(sourcePath, cancellationToken);
        if (!string.Equals(actualHash, sourceHistory.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw AppException.Conflict("backup_integrity_failed", "The backup file failed SHA-256 verification.");
        }

        var preRestore = await CreateBackupCoreAsync(context, BackupType.PreRestore, cancellationToken);

        await _db.Database.CloseConnectionAsync();
        SqliteConnection.ClearAllPools();

        var sourceConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = sourcePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();
        var destinationConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false
        }.ToString();

        await using (var source = new SqliteConnection(sourceConnectionString))
        await using (var destination = new SqliteConnection(destinationConnectionString))
        {
            await source.OpenAsync(cancellationToken);
            await destination.OpenAsync(cancellationToken);
            source.BackupDatabase(destination);
            await destination.CloseAsync();
            await source.CloseAsync();
        }

        _db.ChangeTracker.Clear();
        await _db.Database.MigrateAsync(cancellationToken);
        var restoredContext = await PostingSupport.ResolveContextAsync(_db, cancellationToken);

        await EnsureHistoryExistsAsync(sourceHistory, cancellationToken);
        await EnsureHistoryExistsAsync(preRestore, cancellationToken);
        PostingSupport.AddAudit(
            _db,
            restoredContext,
            "backup.restore",
            nameof(BackupHistory),
            sourceHistory.Id,
            $"Restored {sourceHistory.FileName}; pre-restore safety backup {preRestore.FileName}");
        await _db.SaveChangesAsync(cancellationToken);

        return new BackupRestoreResultDto(
            true,
            sourceHistory.FileName,
            ToDto(preRestore),
            DateTimeOffset.UtcNow);
    }

    private async Task<BackupHistory> CreateBackupCoreAsync(
        PostingContext context,
        BackupType backupType,
        CancellationToken cancellationToken)
    {
        var databasePath = ResolveDatabasePath();
        var backupDirectory = ResolveBackupDirectory(databasePath);
        Directory.CreateDirectory(backupDirectory);
        var startedAt = DateTimeOffset.UtcNow;
        var fileName = $"kiryana-{startedAt:yyyyMMdd-HHmmss}-{backupType.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}.db";
        var filePath = Path.Combine(backupDirectory, fileName);
        var relativePath = Path.GetRelativePath(Path.GetDirectoryName(databasePath)!, filePath).Replace('\\', '/');
        var history = new BackupHistory
        {
            StoreId = context.Store.Id,
            BackupType = backupType,
            FileName = fileName,
            RelativePath = relativePath,
            Status = BackupStatus.Started,
            StartedAtUtc = startedAt,
            CreatedByUserId = context.Operator.Id
        };
        _db.BackupHistories.Add(history);
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            var sourceConnection = (SqliteConnection)_db.Database.GetDbConnection();
            if (sourceConnection.State != System.Data.ConnectionState.Open)
            {
                await sourceConnection.OpenAsync(cancellationToken);
            }

            var destinationConnectionString = new SqliteConnectionStringBuilder
            {
                DataSource = filePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false
            }.ToString();
            await using (var destination = new SqliteConnection(destinationConnectionString))
            {
                await destination.OpenAsync(cancellationToken);
                sourceConnection.BackupDatabase(destination);
                await destination.CloseAsync();
            }

            var fileInfo = new FileInfo(filePath);
            history.SizeBytes = fileInfo.Length;
            history.Sha256 = await ComputeSha256Async(filePath, cancellationToken);
            history.Status = BackupStatus.Verified;
            history.CompletedAtUtc = DateTimeOffset.UtcNow;
            PostingSupport.AddAudit(
                _db,
                context,
                "backup.create",
                nameof(BackupHistory),
                history.Id,
                $"{backupType}: {fileName} ({history.SizeBytes} bytes)");
            await _db.SaveChangesAsync(cancellationToken);
            return history;
        }
        catch (Exception exception)
        {
            history.Status = BackupStatus.Failed;
            history.CompletedAtUtc = DateTimeOffset.UtcNow;
            history.Error = exception.Message.Length > 1000 ? exception.Message[..1000] : exception.Message;
            try
            {
                await _db.SaveChangesAsync(CancellationToken.None);
            }
            catch
            {
                // Preserve the original backup failure.
            }

            try
            {
                SqliteConnection.ClearAllPools();
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch
            {
                // A failed cleanup should not hide the original failure.
            }

            throw new AppException("backup_failed", "The database backup could not be created.", 500);
        }
    }

    private async Task EnsureHistoryExistsAsync(BackupHistory source, CancellationToken cancellationToken)
    {
        var exists = await _db.BackupHistories.AnyAsync(
            item => item.FileName == source.FileName,
            cancellationToken);
        if (exists)
        {
            return;
        }

        _db.BackupHistories.Add(new BackupHistory
        {
            Id = source.Id,
            StoreId = source.StoreId,
            BackupType = source.BackupType,
            FileName = source.FileName,
            RelativePath = source.RelativePath,
            SizeBytes = source.SizeBytes,
            Sha256 = source.Sha256,
            Status = source.Status,
            StartedAtUtc = source.StartedAtUtc,
            CompletedAtUtc = source.CompletedAtUtc,
            CreatedByUserId = source.CreatedByUserId,
            Error = source.Error
        });
    }

    private string ResolveDatabasePath()
    {
        var connection = (SqliteConnection)_db.Database.GetDbConnection();
        var dataSource = connection.DataSource;
        if (string.IsNullOrWhiteSpace(dataSource) || dataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
        {
            throw AppException.Conflict("backup_unsupported", "SQLite backups require a file-backed database.");
        }

        return Path.GetFullPath(dataSource);
    }

    private string ResolveBackupDirectory(string databasePath)
    {
        var databaseDirectory = Path.GetDirectoryName(databasePath)
            ?? throw AppException.Conflict("backup_unsupported", "The database directory could not be resolved.");
        var configured = _configuration["Backup:Directory"];
        if (string.IsNullOrWhiteSpace(configured))
        {
            return Path.GetFullPath(Path.Combine(databaseDirectory, "backups"));
        }

        return Path.IsPathRooted(configured)
            ? Path.GetFullPath(configured)
            : Path.GetFullPath(Path.Combine(databaseDirectory, configured));
    }

    private static string ResolveContainedBackupPath(string databaseDirectory, string backupDirectory, string relativePath)
    {
        var root = Path.GetFullPath(backupDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var candidate = Path.GetFullPath(Path.Combine(databaseDirectory, relativePath));
        if (!candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            throw AppException.Validation("backup_path_invalid", "Backup path is outside the configured backup directory.");
        }

        return candidate;
    }

    private static async Task<string> ComputeSha256Async(string filePath, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static BackupHistoryDto ToDto(BackupHistory item)
    {
        return new BackupHistoryDto(
            item.Id,
            item.BackupType.ToString(),
            item.FileName,
            item.RelativePath,
            item.SizeBytes,
            item.Sha256,
            item.Status.ToString(),
            item.StartedAtUtc,
            item.CompletedAtUtc,
            item.Error);
    }
}
