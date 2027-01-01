using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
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
/// and integrity before touching the live database file. Optional AES-256-GCM encryption and
/// retention are controlled by configuration so the same code path works for manual and
/// scheduled backups.
/// </summary>
public sealed class BackupService : IBackupService
{
    private const int ChunkSize = 1024 * 1024;
    private static readonly byte[] EncryptionMagic = "KPOSENC1"u8.ToArray();
    private static readonly SemaphoreSlim ScheduledGate = new(1, 1);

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
                item.Error,
                item.FileName.EndsWith(".enc", StringComparison.OrdinalIgnoreCase)))
            .ToListAsync(cancellationToken);
    }

    public async Task<BackupPolicyDto> GetBackupPolicyAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "backup.manage", cancellationToken);
        return GetPolicy();
    }

    public async Task<BackupHistoryDto> CreateBackupAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "backup.manage", cancellationToken);
        var history = await CreateBackupCoreAsync(context, BackupType.Manual, cancellationToken);
        return ToDto(history);
    }

    public async Task<BackupHistoryDto?> CreateScheduledBackupIfDueAsync(CancellationToken cancellationToken = default)
    {
        if (!GetBool("Backup:ScheduleEnabled", false))
        {
            return null;
        }

        await ScheduledGate.WaitAsync(cancellationToken);
        try
        {
            var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
            var intervalMinutes = Math.Clamp(GetInt("Backup:ScheduleIntervalMinutes", 1440, 1, 10_080), 1, 10_080);
            var lastScheduled = await _db.BackupHistories
                .Where(item => item.StoreId == context.Store.Id && item.BackupType == BackupType.Scheduled)
                .OrderByDescending(item => item.StartedAtUtc)
                .ThenByDescending(item => item.Id)
                .FirstOrDefaultAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            if (lastScheduled is not null && lastScheduled.StartedAtUtc.AddMinutes(intervalMinutes) > now)
            {
                return null;
            }

            var history = await CreateBackupCoreAsync(context, BackupType.Scheduled, cancellationToken);
            return ToDto(history);
        }
        finally
        {
            ScheduledGate.Release();
        }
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

        var encrypted = await IsEncryptedFileAsync(sourcePath, cancellationToken);
        var encryptionKey = ResolveEncryptionKey();
        if (encrypted && encryptionKey is null)
        {
            throw AppException.Validation("backup_encryption_key_missing", "This backup is encrypted but Backup:EncryptionKey is not configured.");
        }

        string? decryptedPath = null;
        PreparedMediaRestore? preparedMedia = null;
        try
        {
            preparedMedia = await PrepareMediaRestoreAsync(
                GetMediaSidecarPath(sourcePath),
                databaseDirectory,
                encryptionKey,
                cancellationToken);
            var restorePath = sourcePath;
            if (encrypted)
            {
                decryptedPath = Path.Combine(backupDirectory, $".restore-{Guid.NewGuid():N}.db");
                await DecryptFileAsync(sourcePath, decryptedPath, encryptionKey!, cancellationToken);
                restorePath = decryptedPath;
            }

            var preRestore = await CreateBackupCoreAsync(context, BackupType.PreRestore, cancellationToken, sourceHistory.Id);

            await _db.Database.CloseConnectionAsync();
            SqliteConnection.ClearAllPools();

            var sourceConnectionString = new SqliteConnectionStringBuilder
            {
                DataSource = restorePath,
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
            if (preparedMedia is not null)
            {
                ApplyPreparedMedia(databaseDirectory, preparedMedia);
            }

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
        finally
        {
            if (decryptedPath is not null)
            {
                try
                {
                    if (File.Exists(decryptedPath))
                    {
                        File.Delete(decryptedPath);
                    }
                }
                catch
                {
                    // Never expose a decrypted restore copy longer than necessary.
                }
            }

            if (preparedMedia is not null)
            {
                try
                {
                    if (Directory.Exists(preparedMedia.TempRoot))
                    {
                        Directory.Delete(preparedMedia.TempRoot, recursive: true);
                    }
                }
                catch
                {
                    // Best-effort cleanup of restore staging.
                }
            }
        }
    }

    private async Task<BackupHistory> CreateBackupCoreAsync(
        PostingContext context,
        BackupType backupType,
        CancellationToken cancellationToken,
        Guid? protectedBackupId = null)
    {
        var databasePath = ResolveDatabasePath();
        var backupDirectory = ResolveBackupDirectory(databasePath);
        Directory.CreateDirectory(backupDirectory);
        var encryptionKey = ResolveEncryptionKey();
        var encrypted = encryptionKey is not null;
        var startedAt = DateTimeOffset.UtcNow;
        var fileName = $"kiryana-{startedAt:yyyyMMdd-HHmmss}-{backupType.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}.db"
                       + (encrypted ? ".enc" : string.Empty);
        var filePath = Path.Combine(backupDirectory, fileName);
        var mediaSidecarPath = GetMediaSidecarPath(filePath);
        var workPath = encrypted ? Path.Combine(backupDirectory, $".{Guid.NewGuid():N}.backup.tmp") : filePath;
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
                DataSource = workPath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false
            }.ToString();
            await using (var destination = new SqliteConnection(destinationConnectionString))
            {
                await destination.OpenAsync(cancellationToken);
                sourceConnection.BackupDatabase(destination);
                await destination.CloseAsync();
            }

            if (encrypted)
            {
                await EncryptFileAsync(workPath, filePath, encryptionKey!, cancellationToken);
                File.Delete(workPath);
            }

            await CreateMediaArchiveAsync(
                Path.Combine(Path.GetDirectoryName(databasePath)!, "media"),
                mediaSidecarPath,
                encryptionKey,
                cancellationToken);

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
                $"{backupType}: {fileName} ({history.SizeBytes} bytes){(encrypted ? " encrypted" : string.Empty)}; database and media archive");
            await _db.SaveChangesAsync(cancellationToken);
            await PruneExpiredBackupsAsync(context, history.Id, protectedBackupId, cancellationToken);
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
                if (File.Exists(workPath))
                {
                    File.Delete(workPath);
                }

                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }

                if (File.Exists(mediaSidecarPath))
                {
                    File.Delete(mediaSidecarPath);
                }
            }
            catch
            {
                // A failed cleanup should not hide the original failure.
            }

            if (exception is AppException)
            {
                throw;
            }

            throw new AppException("backup_failed", "The database backup could not be created.", 500);
        }
    }

    private async Task PruneExpiredBackupsAsync(PostingContext context, Guid keepId, Guid? protectedBackupId, CancellationToken cancellationToken)
    {
        var retentionDays = GetInt("Backup:RetentionDays", 30, 0, 3650);
        var retentionCount = GetInt("Backup:RetentionCount", 30, 0, 1000);
        if (retentionDays == 0 && retentionCount == 0)
        {
            return;
        }

        var databasePath = ResolveDatabasePath();
        var databaseDirectory = Path.GetDirectoryName(databasePath)
            ?? throw AppException.Conflict("backup_unsupported", "The database directory could not be resolved.");
        var backupDirectory = ResolveBackupDirectory(databasePath);
        var eligible = await _db.BackupHistories
            .Where(item => item.StoreId == context.Store.Id
                           && (item.Status == BackupStatus.Verified || item.Status == BackupStatus.Completed))
            .OrderByDescending(item => item.StartedAtUtc)
            .ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken);
        var keep = new HashSet<Guid> { keepId };
        if (protectedBackupId is Guid protectedId)
        {
            keep.Add(protectedId);
        }

        if (retentionCount > 0)
        {
            foreach (var item in eligible.Take(retentionCount))
            {
                keep.Add(item.Id);
            }
        }

        if (retentionDays > 0)
        {
            var cutoff = DateTimeOffset.UtcNow.AddDays(-retentionDays);
            foreach (var item in eligible.Where(item => item.StartedAtUtc >= cutoff))
            {
                keep.Add(item.Id);
            }
        }

        var pruned = 0;
        foreach (var item in eligible.Where(item => !keep.Contains(item.Id)))
        {
            try
            {
                var path = ResolveContainedBackupPath(databaseDirectory, backupDirectory, item.RelativePath);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                var mediaSidecarPath = GetMediaSidecarPath(path);
                if (File.Exists(mediaSidecarPath))
                {
                    File.Delete(mediaSidecarPath);
                }

                _db.BackupHistories.Remove(item);
                pruned++;
            }
            catch
            {
                // Leave the history row intact if the file could not be removed.
            }
        }

        if (pruned > 0)
        {
            PostingSupport.AddAudit(
                _db,
                context,
                "backup.prune",
                nameof(BackupHistory),
                keepId,
                $"Pruned {pruned} backup file(s) by retention policy.");
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task EnsureHistoryExistsAsync(BackupHistory source, CancellationToken cancellationToken)
    {
        var existing = await _db.BackupHistories.FirstOrDefaultAsync(
            item => item.Id == source.Id,
            cancellationToken);
        if (existing is null)
        {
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
            return;
        }

        existing.BackupType = source.BackupType;
        existing.FileName = source.FileName;
        existing.RelativePath = source.RelativePath;
        existing.SizeBytes = source.SizeBytes;
        existing.Sha256 = source.Sha256;
        existing.Status = source.Status;
        existing.StartedAtUtc = source.StartedAtUtc;
        existing.CompletedAtUtc = source.CompletedAtUtc;
        existing.CreatedByUserId = source.CreatedByUserId;
        existing.Error = source.Error;
    }

    private BackupPolicyDto GetPolicy()
    {
        return new BackupPolicyDto(
            GetBool("Backup:ScheduleEnabled", false),
            Math.Clamp(GetInt("Backup:ScheduleIntervalMinutes", 1440, 1, 10_080), 1, 10_080),
            GetInt("Backup:RetentionDays", 30, 0, 3650),
            GetInt("Backup:RetentionCount", 30, 0, 1000),
            ResolveEncryptionKey() is not null);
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

    private byte[]? ResolveEncryptionKey()
    {
        var raw = _configuration["Backup:EncryptionKey"];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return SHA256.HashData(Encoding.UTF8.GetBytes(raw));
    }

    private bool GetBool(string key, bool fallback)
    {
        var value = _configuration[key];
        return bool.TryParse(value, out var parsed) ? parsed : fallback;
    }

    private int GetInt(string key, int fallback, int min, int max)
    {
        var value = _configuration[key];
        return int.TryParse(value, out var parsed) ? Math.Clamp(parsed, min, max) : fallback;
    }

    private static async Task<string> ComputeSha256Async(string filePath, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static async Task<bool> IsEncryptedFileAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var header = new byte[EncryptionMagic.Length];
        var read = await stream.ReadAsync(header, cancellationToken);
        return read == header.Length && header.AsSpan().SequenceEqual(EncryptionMagic);
    }

    private static async Task EncryptFileAsync(string sourcePath, string destinationPath, byte[] key, CancellationToken cancellationToken)
    {
        var partialPath = destinationPath + ".partial";
        try
        {
            await using var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using var output = new FileStream(partialPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            var plaintextLength = input.Length;
            var nonceBase = RandomNumberGenerator.GetBytes(12);
            var header = new byte[EncryptionMagic.Length + 12 + 8];
            EncryptionMagic.CopyTo(header, 0);
            nonceBase.CopyTo(header, EncryptionMagic.Length);
            BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(EncryptionMagic.Length + 12), plaintextLength);
            await output.WriteAsync(header, cancellationToken);

            using var aes = new AesGcm(key, 16);
            var plainBuffer = new byte[ChunkSize];
            var cipherBuffer = new byte[ChunkSize];
            var tag = new byte[16];
            var nonce = new byte[12];
            var aad = new byte[16];
            long remaining = plaintextLength;
            long chunkIndex = 0;
            while (remaining > 0)
            {
                var chunkLength = (int)Math.Min(ChunkSize, remaining);
                await input.ReadExactlyAsync(plainBuffer.AsMemory(0, chunkLength), cancellationToken);
                BuildChunkNonce(nonceBase, chunkIndex, nonce);
                BinaryPrimitives.WriteInt64LittleEndian(aad.AsSpan(0), chunkIndex);
                BinaryPrimitives.WriteInt64LittleEndian(aad.AsSpan(8), plaintextLength);
                aes.Encrypt(
                    nonce,
                    plainBuffer.AsSpan(0, chunkLength),
                    cipherBuffer.AsSpan(0, chunkLength),
                    tag,
                    aad);
                await output.WriteAsync(cipherBuffer.AsMemory(0, chunkLength), cancellationToken);
                await output.WriteAsync(tag, cancellationToken);
                remaining -= chunkLength;
                chunkIndex++;
            }

            if (input.ReadByte() != -1)
            {
                throw new IOException("Backup source changed size during encryption.");
            }

            await output.FlushAsync(cancellationToken);
            await output.DisposeAsync();
            File.Move(partialPath, destinationPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(partialPath))
            {
                try { File.Delete(partialPath); } catch { /* cleanup best effort */ }
            }
        }
    }

    private static async Task DecryptFileAsync(string sourcePath, string destinationPath, byte[] key, CancellationToken cancellationToken)
    {
        try
        {
            await using var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var header = new byte[EncryptionMagic.Length + 12 + 8];
            await input.ReadExactlyAsync(header, cancellationToken);
            if (!header.AsSpan(0, EncryptionMagic.Length).SequenceEqual(EncryptionMagic))
            {
                throw new CryptographicException("The backup does not have a supported encryption header.");
            }

            var nonceBase = header.AsSpan(EncryptionMagic.Length, 12).ToArray();
            var plaintextLength = BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(EncryptionMagic.Length + 12));
            if (plaintextLength < 0)
            {
                throw new CryptographicException("The encrypted backup header is invalid.");
            }

            await using var output = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using var aes = new AesGcm(key, 16);
            var cipherBuffer = new byte[ChunkSize];
            var plainBuffer = new byte[ChunkSize];
            var tag = new byte[16];
            var nonce = new byte[12];
            var aad = new byte[16];
            long remaining = plaintextLength;
            long chunkIndex = 0;
            while (remaining > 0)
            {
                var chunkLength = (int)Math.Min(ChunkSize, remaining);
                await input.ReadExactlyAsync(cipherBuffer.AsMemory(0, chunkLength), cancellationToken);
                await input.ReadExactlyAsync(tag, cancellationToken);
                BuildChunkNonce(nonceBase, chunkIndex, nonce);
                BinaryPrimitives.WriteInt64LittleEndian(aad.AsSpan(0), chunkIndex);
                BinaryPrimitives.WriteInt64LittleEndian(aad.AsSpan(8), plaintextLength);
                aes.Decrypt(
                    nonce,
                    cipherBuffer.AsSpan(0, chunkLength),
                    tag,
                    plainBuffer.AsSpan(0, chunkLength),
                    aad);
                await output.WriteAsync(plainBuffer.AsMemory(0, chunkLength), cancellationToken);
                remaining -= chunkLength;
                chunkIndex++;
            }

            if (input.ReadByte() != -1)
            {
                throw new CryptographicException("The encrypted backup contains trailing data.");
            }

            await output.FlushAsync(cancellationToken);
        }
        catch (CryptographicException)
        {
            throw AppException.Conflict("backup_integrity_failed", "The encrypted backup failed authentication with the configured key.");
        }
        catch (EndOfStreamException)
        {
            throw AppException.Conflict("backup_integrity_failed", "The encrypted backup is truncated or corrupt.");
        }
        catch (Exception exception) when (exception is IOException or OverflowException)
        {
            throw AppException.Conflict("backup_integrity_failed", "The encrypted backup could not be decrypted.");
        }
    }

    private static string GetMediaSidecarPath(string backupPath)
    {
        return backupPath + ".media";
    }

    private static async Task CreateMediaArchiveAsync(
        string mediaDirectory,
        string destinationPath,
        byte[]? encryptionKey,
        CancellationToken cancellationToken)
    {
        var tempZipPath = destinationPath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            await using (var zipStream = new FileStream(tempZipPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create))
            {
                if (Directory.Exists(mediaDirectory))
                {
                    var mediaRoot = Path.GetFullPath(mediaDirectory)
                        .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    foreach (var file in Directory.EnumerateFiles(mediaDirectory, "*", SearchOption.AllDirectories)
                                 .OrderBy(item => item, StringComparer.OrdinalIgnoreCase))
                    {
                        var fullPath = Path.GetFullPath(file);
                        if (!fullPath.StartsWith(mediaRoot, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var relativePath = Path.GetRelativePath(mediaDirectory, fullPath).Replace('\\', '/');
                        var entry = archive.CreateEntry("media/" + relativePath, CompressionLevel.Optimal);
                        await using var source = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                        await using var target = entry.Open();
                        await source.CopyToAsync(target, cancellationToken);
                    }
                }
            }

            if (encryptionKey is not null)
            {
                await EncryptFileAsync(tempZipPath, destinationPath, encryptionKey, cancellationToken);
            }
            else
            {
                File.Move(tempZipPath, destinationPath, overwrite: true);
            }
        }
        finally
        {
            if (File.Exists(tempZipPath))
            {
                try { File.Delete(tempZipPath); } catch { /* cleanup best effort */ }
            }
        }
    }

    private static async Task<PreparedMediaRestore?> PrepareMediaRestoreAsync(
        string sidecarPath,
        string databaseDirectory,
        byte[]? encryptionKey,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(sidecarPath))
        {
            return null;
        }

        var tempRoot = Path.Combine(databaseDirectory, $".restore-media-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var zipPath = sidecarPath;
            if (await IsEncryptedFileAsync(sidecarPath, cancellationToken))
            {
                if (encryptionKey is null)
                {
                    throw AppException.Validation("backup_encryption_key_missing", "This backup media archive is encrypted but Backup:EncryptionKey is not configured.");
                }

                zipPath = Path.Combine(tempRoot, "media.zip");
                await DecryptFileAsync(sidecarPath, zipPath, encryptionKey, cancellationToken);
            }

            var mediaRoot = Path.Combine(tempRoot, "media");
            var mediaPrefix = Path.GetFullPath(mediaRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            try
            {
                await using var zipStream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read);
                foreach (var entry in archive.Entries)
                {
                    var normalized = entry.FullName.Replace('\\', '/');
                    if (string.IsNullOrEmpty(normalized) || normalized.EndsWith('/'))
                    {
                        continue;
                    }

                    if (!normalized.StartsWith("media/", StringComparison.Ordinal))
                    {
                        throw new InvalidDataException("Backup media entry is outside the media directory.");
                    }

                    var relativePath = normalized["media/".Length..];
                    if (relativePath.Length == 0
                        || Path.IsPathRooted(relativePath)
                        || relativePath.Split('/').Any(part => part.Length == 0 || part == "." || part == ".."))
                    {
                        throw new InvalidDataException("Backup media entry path is invalid.");
                    }

                    var destinationPath = Path.GetFullPath(Path.Combine(
                        mediaRoot,
                        relativePath.Replace('/', Path.DirectorySeparatorChar)));
                    if (!destinationPath.StartsWith(mediaPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("Backup media entry path escapes the media directory.");
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
                    await using var entryStream = entry.Open();
                    await using var destinationStream = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    await entryStream.CopyToAsync(destinationStream, cancellationToken);
                }
            }
            catch (InvalidDataException)
            {
                throw AppException.Conflict("backup_integrity_failed", "The backup media archive is corrupt or unsafe.");
            }

            return new PreparedMediaRestore(tempRoot, Directory.Exists(mediaRoot) ? mediaRoot : null);
        }
        catch
        {
            try
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
            catch
            {
                // Preserve the original restore failure.
            }

            throw;
        }
    }

    private static void ApplyPreparedMedia(string databaseDirectory, PreparedMediaRestore prepared)
    {
        var mediaDirectory = Path.Combine(databaseDirectory, "media");
        var oldMediaDirectory = Path.Combine(databaseDirectory, $".media-restore-old-{Guid.NewGuid():N}");
        var movedExisting = false;
        if (Directory.Exists(mediaDirectory))
        {
            Directory.Move(mediaDirectory, oldMediaDirectory);
            movedExisting = true;
        }

        try
        {
            if (prepared.MediaDirectory is not null)
            {
                Directory.Move(prepared.MediaDirectory, mediaDirectory);
            }
        }
        catch
        {
            if (!Directory.Exists(mediaDirectory) && movedExisting && Directory.Exists(oldMediaDirectory))
            {
                try { Directory.Move(oldMediaDirectory, mediaDirectory); } catch { /* preserve original failure */ }
            }

            throw;
        }

        if (movedExisting && Directory.Exists(oldMediaDirectory))
        {
            try { Directory.Delete(oldMediaDirectory, recursive: true); } catch { /* cleanup best effort */ }
        }
    }

    private static void BuildChunkNonce(byte[] nonceBase, long chunkIndex, byte[] nonce)
    {
        nonceBase.CopyTo(nonce, 0);
        for (var index = 0; index < 4; index++)
        {
            nonce[8 + index] ^= (byte)(chunkIndex >> (8 * index));
        }
    }

    private sealed record PreparedMediaRestore(string TempRoot, string? MediaDirectory);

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
            item.Error,
            item.FileName.EndsWith(".enc", StringComparison.OrdinalIgnoreCase));
    }
}
