using KiryanaPOS.Application.Common;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.SystemManagement;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

internal sealed record PostingContext(Store Store, Branch Branch, User Operator, DateOnly BusinessDate);

internal sealed record JournalDraftLine(
    Guid AccountId,
    long DebitPaisa,
    long CreditPaisa,
    Guid? CustomerId = null,
    Guid? SupplierId = null,
    string? Description = null);

internal static class PostingSupport
{
    public static async Task<PostingContext> ResolveContextAsync(KiryanaDbContext db, CancellationToken cancellationToken)
    {
        var store = await db.Stores
            .Where(item => item.IsActive)
            .OrderBy(item => item.Code)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new AppException("setup_missing", "The store has not been initialized.", 503);

        var userQuery = db.Users.Where(item => item.StoreId == store.Id && !item.IsDeleted && item.IsActive);
        var user = db.CurrentUserId is Guid currentUserId
            ? await userQuery.SingleOrDefaultAsync(item => item.Id == currentUserId, cancellationToken)
            : await userQuery.OrderBy(item => item.UserName == "owner" ? 0 : 1).ThenBy(item => item.UserName).FirstOrDefaultAsync(cancellationToken);
        if (user is null) throw new AppException("setup_missing", "No active operator exists for the store.", 503);

        var branchQuery = db.Branches
            .Where(item => item.StoreId == store.Id && !item.IsDeleted && item.IsActive);
        var branch = await branchQuery
            .FirstOrDefaultAsync(item => item.Id == user.HomeBranchId, cancellationToken)
            ?? await branchQuery
                .OrderByDescending(item => item.IsHeadOffice)
                .ThenBy(item => item.Code)
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw new AppException("setup_missing", "No active branch exists for the store.", 503);

        var businessDate = BusinessTime.ToBusinessDate(DateTimeOffset.UtcNow, store.TimeZoneId);
        return new PostingContext(store, branch, user, businessDate);
    }

    public static async Task<Guid> EnsureOpenPeriodAsync(
        KiryanaDbContext db,
        Guid storeId,
        DateOnly postingDate,
        CancellationToken cancellationToken)
    {
        var period = await db.FiscalPeriods
            .Where(item => item.StoreId == storeId && item.StartDate <= postingDate && item.EndDate >= postingDate)
            .OrderByDescending(item => item.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (period is not null)
        {
            if (period.Status != FiscalPeriodStatus.Open)
            {
                throw AppException.Conflict("period_closed", $"The fiscal period '{period.Name}' is closed.");
            }

            return period.Id;
        }

        throw AppException.Validation(
            "period_not_open",
            $"No open fiscal period covers {postingDate:yyyy-MM-dd}. Create or reopen the fiscal period before posting.");
    }

    public static DateTimeOffset ResolveEntryTimestamp(DateTimeOffset? requested, DateTimeOffset now)
    {
        if (requested is null)
        {
            return now;
        }

        if (requested.Value > now.AddMinutes(1))
        {
            throw AppException.Validation("posting_date_invalid", "A backdated posting date cannot be in the future.");
        }

        return requested.Value.ToUniversalTime();
    }

    public static async Task<Guid?> ResolveDeviceRegistrationIdAsync(
        KiryanaDbContext db,
        PostingContext context,
        Guid? requestedDeviceId,
        CancellationToken cancellationToken)
    {
        var deviceId = requestedDeviceId ?? db.CurrentDeviceRegistrationId;
        if (deviceId is null)
        {
            return null;
        }

        var device = await db.DeviceRegistrations.FirstOrDefaultAsync(
            item => item.Id == deviceId.Value
                    && item.StoreId == context.Store.Id
                    && item.IsActive
                    && (item.BranchId == null || item.BranchId == context.Branch.Id),
            cancellationToken)
            ?? throw AppException.Validation("device_registration_invalid", "Select an active registered device for this branch.");

        device.LastSeenAtUtc = DateTimeOffset.UtcNow;
        return device.Id;
    }

    public static async Task<Dictionary<string, Guid>> GetAccountIdsAsync(
        KiryanaDbContext db,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        return await db.Accounts
            .Where(item => item.StoreId == storeId && !item.IsDeleted)
            .Select(item => new { item.Code, item.Id })
            .ToDictionaryAsync(item => item.Code, item => item.Id, StringComparer.Ordinal, cancellationToken);
    }

    public static Guid RequireAccount(IReadOnlyDictionary<string, Guid> accounts, string code)
    {
        if (!accounts.TryGetValue(code, out var id))
        {
            throw new AppException("setup_missing", $"System account {code} is missing.", 503);
        }

        return id;
    }

    public static async Task<string> ReserveNumberAsync(
        KiryanaDbContext db,
        INumberSequenceAllocator allocator,
        PostingContext context,
        DocumentType documentType,
        CancellationToken cancellationToken)
    {
        var (prefix, resetPolicy) = DocumentNumbering.For(documentType);
        var allocated = await allocator.AllocateAsync(
            context.Store.Id,
            context.Branch.Id,
            documentType,
            context.BusinessDate,
            "DEFAULT",
            prefix,
            6,
            resetPolicy,
            cancellationToken);
        return allocated.DocumentNumber;
    }

    public static JournalEntry? AddJournal(
        KiryanaDbContext db,
        PostingContext context,
        Guid fiscalPeriodId,
        string documentNumber,
        DocumentType sourceType,
        Guid? sourceId,
        string? sourceNumber,
        string description,
        IReadOnlyList<JournalDraftLine> rawLines,
        Guid? reversalOfJournalEntryId = null,
        DateOnly? postingDate = null)
    {
        var lines = rawLines.Where(line => line.DebitPaisa != 0 || line.CreditPaisa != 0).ToList();
        if (lines.Count == 0)
        {
            return null;
        }

        long debitTotal = 0;
        long creditTotal = 0;
        foreach (var line in lines)
        {
            var hasDebit = line.DebitPaisa > 0;
            var hasCredit = line.CreditPaisa > 0;
            if (line.DebitPaisa < 0 || line.CreditPaisa < 0 || hasDebit == hasCredit)
            {
                throw new InvalidOperationException("A journal line must have exactly one positive debit or credit amount.");
            }

            debitTotal = checked(debitTotal + line.DebitPaisa);
            creditTotal = checked(creditTotal + line.CreditPaisa);
        }

        if (lines.Count < 2 || debitTotal <= 0 || debitTotal != creditTotal)
        {
            throw new InvalidOperationException(
                $"Journal '{description}' is not balanced (debits {debitTotal}, credits {creditTotal}, lines {lines.Count}).");
        }

        var now = DateTimeOffset.UtcNow;
        var entry = new JournalEntry
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            FiscalPeriodId = fiscalPeriodId,
            DocumentNumber = documentNumber,
            EntryDateUtc = now,
            PostingDate = postingDate ?? context.BusinessDate,
            Description = description,
            SourceDocumentType = sourceType,
            SourceDocumentId = sourceId,
            SourceDocumentNumber = sourceNumber,
            Status = JournalEntryStatus.Posted,
            ReversalOfJournalEntryId = reversalOfJournalEntryId,
            TotalDebitPaisa = debitTotal,
            TotalCreditPaisa = creditTotal,
            CurrencyCode = context.Store.CurrencyCode,
            PostedAtUtc = now,
            PostedByUserId = context.Operator.Id,
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id
        };
        db.JournalEntries.Add(entry);

        var lineNumber = 1;
        foreach (var line in lines)
        {
            db.JournalLines.Add(new JournalLine
            {
                JournalEntryId = entry.Id,
                LineNumber = lineNumber++,
                AccountId = line.AccountId,
                DebitPaisa = line.DebitPaisa,
                CreditPaisa = line.CreditPaisa,
                CustomerId = line.CustomerId,
                SupplierId = line.SupplierId,
                Description = line.Description
            });
        }

        return entry;
    }

    public static void AddAudit(
        KiryanaDbContext db,
        PostingContext context,
        string action,
        string entityType,
        Guid entityId,
        string? details = null,
        string? beforeJson = null,
        string? afterJson = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            UserId = context.Operator.Id,
            DeviceRegistrationId = db.CurrentDeviceRegistrationId,
            OccurredAtUtc = DateTimeOffset.UtcNow,
            Action = action,
            EntityType = entityType,
            EntityId = entityId.ToString(),
            CorrelationId = db.CurrentCorrelationId,
            HttpMethod = db.CurrentHttpMethod,
            Path = db.CurrentPath,
            IpAddress = db.CurrentIpAddress,
            Outcome = "Success",
            Details = details,
            BeforeJson = beforeJson,
            AfterJson = afterJson
        });
    }

    public static async Task<bool> IsOpenCashSessionRequiredAsync(
        KiryanaDbContext db,
        Guid storeId,
        Guid branchId,
        PaymentMethod method,
        CancellationToken cancellationToken)
    {
        if (!method.IsCashDrawer)
        {
            return false;
        }

        var exists = await db.CashSessions.AnyAsync(
            session => session.StoreId == storeId
                       && session.BranchId == branchId
                       && session.Status == CashSessionStatus.Open,
            cancellationToken);
        if (!exists)
        {
            throw AppException.Validation("cash_session_required", "Open a cash drawer session before recording cash movements.");
        }

        return true;
    }

    public static async Task<CashSession> GetOpenCashSessionAsync(
        KiryanaDbContext db,
        Guid storeId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        var session = await db.CashSessions
            .Where(session => session.StoreId == storeId
                              && session.BranchId == branchId
                              && session.Status == CashSessionStatus.Open)
            .OrderByDescending(session => session.OpenedAtUtc)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppException.Validation("cash_session_required", "Open a cash drawer session before recording cash movements.");
        if (db.CurrentUserId is Guid currentUserId && session.OpenedByUserId != currentUserId)
        {
            var actor = await db.Users.SingleOrDefaultAsync(user => user.Id == currentUserId, cancellationToken);
            if (actor is null || !await PostingPermissions.IsOwnerAsync(db, actor, cancellationToken))
                throw new AppException("cash_session_user_mismatch", "Use a cash session opened by your account.", 403);
        }
        return session;
    }

    public static async Task<long> ExpectedCashAsync(
        KiryanaDbContext db,
        CashSession session,
        CancellationToken cancellationToken)
    {
        var transactions = await db.CashTransactions
            .Where(item => item.CashSessionId == session.Id)
            .Select(item => new { item.Direction, item.AmountPaisa })
            .ToListAsync(cancellationToken);
        // Every drawer movement, including the opening float, is posted as a CashTransaction.
        // Starting from zero avoids double-counting the float when an OpeningFloat row exists.
        long expected = 0;
        foreach (var transaction in transactions)
        {
            expected = checked(expected + (transaction.Direction == CashFlowDirection.In
                ? transaction.AmountPaisa
                : -transaction.AmountPaisa));
        }

        return expected;
    }

    public static async Task EnsureCashAvailableAsync(
        KiryanaDbContext db,
        CashSession session,
        long amountPaisa,
        CancellationToken cancellationToken)
    {
        var expected = await ExpectedCashAsync(db, session, cancellationToken);
        if (expected < amountPaisa)
        {
            throw AppException.Validation(
                "insufficient_cash",
                "The cash drawer does not have enough cash for this payment.");
        }
    }

    public static bool IsLowStock(bool isStockTracked, long quantityMilli, long reorderLevelMilli)
    {
        return isStockTracked && quantityMilli <= reorderLevelMilli && (reorderLevelMilli > 0 || quantityMilli == 0);
    }

    public static List<JournalDraftLine> ReverseJournalLines(IEnumerable<JournalLine> lines, string? descriptionPrefix = "Reversal")
    {
        var reversed = new List<JournalDraftLine>();
        foreach (var line in lines.OrderBy(item => item.LineNumber))
        {
            var prefix = descriptionPrefix ?? "Reversal";
            var description = string.IsNullOrWhiteSpace(line.Description)
                ? prefix
                : $"{prefix}: {line.Description ?? string.Empty}";
            if (description.Length > 512)
            {
                description = description[..512];
            }

            reversed.Add(new JournalDraftLine(
                line.AccountId,
                line.CreditPaisa,
                line.DebitPaisa,
                line.CustomerId,
                line.SupplierId,
                description));
        }

        return reversed;
    }
}
