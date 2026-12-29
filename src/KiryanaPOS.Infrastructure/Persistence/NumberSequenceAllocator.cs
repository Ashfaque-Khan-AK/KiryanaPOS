using System.Globalization;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Persistence;

public sealed record AllocatedDocumentNumber(
    Guid SequenceId,
    long SequenceValue,
    string PeriodKey,
    string DocumentNumber);

public interface INumberSequenceAllocator
{
    /// <summary>
    /// Allocates the next document number inside the caller's active database transaction.
    /// The sequence row is incremented in the same transaction as the business document, so a
    /// rolled-back sale does not consume a number and two terminals can never receive the same one.
    /// </summary>
    Task<AllocatedDocumentNumber> AllocateAsync(
        Guid storeId,
        Guid branchId,
        DocumentType documentType,
        DateOnly businessDate,
        string seriesCode = "DEFAULT",
        string prefix = "",
        int paddingLength = 6,
        SequenceResetPolicy resetPolicy = SequenceResetPolicy.Never,
        CancellationToken cancellationToken = default);
}

public sealed class NumberSequenceAllocator : INumberSequenceAllocator
{
    private readonly KiryanaDbContext _dbContext;

    public NumberSequenceAllocator(KiryanaDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<AllocatedDocumentNumber> AllocateAsync(
        Guid storeId,
        Guid branchId,
        DocumentType documentType,
        DateOnly businessDate,
        string seriesCode = "DEFAULT",
        string prefix = "",
        int paddingLength = 6,
        SequenceResetPolicy resetPolicy = SequenceResetPolicy.Never,
        CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Document numbers must be allocated inside the same transaction that saves the business document.");
        }

        if (string.IsNullOrWhiteSpace(seriesCode) || seriesCode.Length > 16)
        {
            throw new ArgumentException("Series code is required and may not exceed 16 characters.", nameof(seriesCode));
        }

        if (prefix.Length > 16)
        {
            throw new ArgumentException("Prefix may not exceed 16 characters.", nameof(prefix));
        }

        if (paddingLength is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(paddingLength), "Padding length must be between 1 and 12.");
        }

        var periodKey = GetPeriodKey(resetPolicy, businessDate);

        var sequence = await _dbContext.NumberSequences.SingleOrDefaultAsync(
            x => x.BranchId == branchId
                 && x.DocumentType == documentType
                 && x.SeriesCode == seriesCode
                 && x.PeriodKey == periodKey,
            cancellationToken);

        if (sequence is null)
        {
            sequence = new NumberSequence
            {
                StoreId = storeId,
                BranchId = branchId,
                DocumentType = documentType,
                SeriesCode = seriesCode,
                PeriodKey = periodKey,
                Prefix = prefix,
                NextNumber = 1,
                PaddingLength = paddingLength,
                ResetPolicy = resetPolicy,
                IsActive = true
            };
            _dbContext.NumberSequences.Add(sequence);
        }

        if (!sequence.IsActive)
        {
            throw new InvalidOperationException($"Number sequence {documentType}/{seriesCode}/{periodKey} is inactive.");
        }

        var allocatedValue = sequence.NextNumber;
        var documentNumber = FormatDocumentNumber(sequence.Prefix, sequence.PeriodKey, allocatedValue, sequence.PaddingLength);

        if (documentNumber.Length > 40)
        {
            throw new InvalidOperationException("Allocated document number exceeds the 40-character limit.");
        }

        sequence.NextNumber = checked(sequence.NextNumber + 1);
        sequence.UpdatedAtUtc = DateTimeOffset.UtcNow;
        sequence.RowVersion = checked(sequence.RowVersion + 1);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AllocatedDocumentNumber(sequence.Id, allocatedValue, periodKey, documentNumber);
    }

    public static string GetPeriodKey(SequenceResetPolicy resetPolicy, DateOnly businessDate)
    {
        return resetPolicy switch
        {
            SequenceResetPolicy.Never => string.Empty,
            SequenceResetPolicy.Yearly => businessDate.ToString("yyyy", CultureInfo.InvariantCulture),
            SequenceResetPolicy.Monthly => businessDate.ToString("yyyyMM", CultureInfo.InvariantCulture),
            SequenceResetPolicy.Daily => businessDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
            _ => throw new ArgumentOutOfRangeException(nameof(resetPolicy), resetPolicy, "Unknown reset policy.")
        };
    }

    public static string FormatDocumentNumber(string prefix, string periodKey, long value, int paddingLength)
    {
        var number = value.ToString(CultureInfo.InvariantCulture).PadLeft(paddingLength, '0');
        return string.IsNullOrEmpty(periodKey)
            ? $"{prefix}{number}"
            : $"{prefix}{periodKey}-{number}";
    }
}
