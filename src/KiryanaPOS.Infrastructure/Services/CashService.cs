using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

public sealed class CashService : ICashService
{
    private readonly KiryanaDbContext _db;
    private readonly INumberSequenceAllocator _allocator;

    public CashService(KiryanaDbContext db, INumberSequenceAllocator allocator)
    {
        _db = db;
        _allocator = allocator;
    }

    public async Task<CashStatusDto> GetCashStatusAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var openSession = await _db.CashSessions
            .Where(session => session.BranchId == context.Branch.Id && session.Status == CashSessionStatus.Open)
            .OrderByDescending(session => session.OpenedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var canViewAllCash = _db.CurrentUserId is not null
            && await PostingPermissions.HasAsync(_db, context.Operator, "cash.view.all", cancellationToken);
        var canViewExpenses = _db.CurrentUserId is null
            || await PostingPermissions.HasAsync(_db, context.Operator, "expenses.view", cancellationToken);
        var canViewOpenSession = _db.CurrentUserId is null || canViewAllCash
            || openSession?.OpenedByUserId == context.Operator.Id;

        var registerName = openSession is not null
            ? await _db.CashRegisters.Where(register => register.Id == openSession.CashRegisterId).Select(register => register.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        registerName ??= await _db.CashRegisters
            .Where(register => register.BranchId == context.Branch.Id && !register.IsDeleted)
            .OrderBy(register => register.Code)
            .Select(register => register.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        long expectedCash = openSession is not null && canViewOpenSession
            ? await PostingSupport.ExpectedCashAsync(_db, openSession, cancellationToken)
            : 0;

        var transactionsQuery = _db.CashTransactions.Where(item => item.BranchId == context.Branch.Id);
        transactionsQuery = openSession is not null
            ? transactionsQuery.Where(item => item.CashSessionId == openSession.Id)
            : transactionsQuery;
        var transactions = canViewOpenSession ? await transactionsQuery
            .OrderByDescending(item => item.OccurredAtUtc)
            .ThenByDescending(item => item.Id)
            .Take(100)
            .Select(item => new CashTransactionDto(
                item.Id,
                item.OccurredAtUtc,
                item.TransactionType.ToString(),
                item.Direction.ToString(),
                item.AmountPaisa,
                item.Description,
                item.SourceDocumentNumber))
            .ToListAsync(cancellationToken) : [];

        var categories = await _db.ExpenseCategories
            .Where(category => category.StoreId == context.Store.Id && !category.IsDeleted && category.IsActive)
            .OrderBy(category => category.Code)
            .Select(category => new ExpenseCategoryDto(category.Id, category.Code, category.Name))
            .ToListAsync(cancellationToken);

        var expenses = canViewExpenses ? await _db.Expenses
            .Where(expense => expense.StoreId == context.Store.Id)
            .OrderByDescending(expense => expense.ExpenseDateUtc)
            .ThenByDescending(expense => expense.Id)
            .Take(100)
            .ToListAsync(cancellationToken) : [];
        var expenseCategoryNames = await _db.ExpenseCategories
            .Where(category => category.StoreId == context.Store.Id)
            .ToDictionaryAsync(category => category.Id, category => category.Name, cancellationToken);
        var methodNames = await _db.PaymentMethods
            .Where(method => method.StoreId == context.Store.Id)
            .ToDictionaryAsync(method => method.Id, method => method.Name, cancellationToken);

        var expenseDtos = expenses.Select(expense => new ExpenseDto(
            expense.Id,
            expense.DocumentNumber,
            expense.ExpenseDateUtc,
            expenseCategoryNames.GetValueOrDefault(expense.ExpenseCategoryId, string.Empty),
            methodNames.GetValueOrDefault(expense.PaymentMethodId, string.Empty),
            expense.Description,
            expense.PayeeName,
            expense.AmountPaisa,
            expense.Status.ToString(),
            expense.ReversalOfExpenseId)).ToList();

        return new CashStatusDto(
            openSession is not null,
            canViewOpenSession ? openSession?.Id : null,
            canViewOpenSession ? openSession?.DocumentNumber : null,
            canViewOpenSession ? openSession?.OpenedAtUtc : null,
            canViewOpenSession ? openSession?.OpeningFloatPaisa ?? 0 : 0,
            expectedCash,
            registerName,
            transactions,
            categories,
            expenseDtos);
    }

    public async Task<CashStatusDto> OpenSessionAsync(OpenCashSessionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.OpeningFloatPaisa < 0)
        {
            throw AppException.Validation("amount_invalid", "Opening float cannot be negative.");
        }

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var existing = await _db.CashSessions.AnyAsync(
            session => session.BranchId == context.Branch.Id && session.Status == CashSessionStatus.Open,
            cancellationToken);
        if (existing)
        {
            throw AppException.Conflict("cash_session_open", "A cash drawer session is already open.");
        }

        var register = await _db.CashRegisters
            .Where(item => item.BranchId == context.Branch.Id && !item.IsDeleted && item.IsActive)
            .OrderBy(item => item.Code)
            .FirstOrDefaultAsync(cancellationToken) ?? throw AppException.Validation("cash_register_missing", "No active cash register exists.");

        var now = DateTimeOffset.UtcNow;
        var sessionNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.CashSession, cancellationToken);
        var session = new CashSession
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            CashRegisterId = register.Id,
            DocumentNumber = sessionNumber,
            OpenedByUserId = context.Operator.Id,
            OpenedAtUtc = now,
            OpeningFloatPaisa = request.OpeningFloatPaisa,
            Status = CashSessionStatus.Open,
            Notes = Clean(request.Notes),
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id,
            RowVersion = 1
        };
        _db.CashSessions.Add(session);

        if (request.OpeningFloatPaisa > 0)
        {
            var openingPeriodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
            var openingJournalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
            var openingAccounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);

            _db.CashTransactions.Add(new CashTransaction
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                CashRegisterId = register.Id,
                CashSessionId = session.Id,
                TransactionType = CashTransactionType.OpeningFloat,
                Direction = CashFlowDirection.In,
                AmountPaisa = request.OpeningFloatPaisa,
                OccurredAtUtc = now,
                Description = "Opening float",
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });

            PostingSupport.AddJournal(
                _db,
                context,
                openingPeriodId,
                openingJournalNumber,
                DocumentType.CashSession,
                session.Id,
                sessionNumber,
                $"Opening float {sessionNumber}",
                [
                    new JournalDraftLine(
                        PostingSupport.RequireAccount(openingAccounts, AccountCodes.CashInDrawer),
                        request.OpeningFloatPaisa,
                        0,
                        Description: "Cash opening float"),
                    new JournalDraftLine(
                        PostingSupport.RequireAccount(openingAccounts, AccountCodes.OwnerEquity),
                        0,
                        request.OpeningFloatPaisa,
                        Description: "Owner cash contribution")
                ]);
        }

        PostingSupport.AddAudit(_db, context, "cash_session.open", nameof(CashSession), session.Id, $"{sessionNumber}: float {request.OpeningFloatPaisa} paisa");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetCashStatusAsync(cancellationToken);
    }

    public async Task<CashStatusDto> CloseSessionAsync(CloseCashSessionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.CountedCashPaisa < 0)
        {
            throw AppException.Validation("amount_invalid", "Counted cash cannot be negative.");
        }

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var session = await _db.CashSessions
            .Where(item => item.BranchId == context.Branch.Id && item.Status == CashSessionStatus.Open)
            .OrderByDescending(item => item.OpenedAtUtc)
            .FirstOrDefaultAsync(cancellationToken) ?? throw AppException.Validation("cash_session_not_open", "No open cash drawer session exists.");
        if (_db.CurrentUserId is not null && session.OpenedByUserId != context.Operator.Id
            && !await PostingPermissions.IsOwnerAsync(_db, context.Operator, cancellationToken))
            throw new AppException("permission_denied", "Only the session owner or an Owner can close this cash session.", 403);

        var expected = await PostingSupport.ExpectedCashAsync(_db, session, cancellationToken);
        if (expected < 0)
        {
            throw AppException.Validation(
                "cash_drawer_overdrawn",
                "The cash drawer expected cash is negative. Record cash receipts to restore a non-negative drawer balance before closing.");
        }

        var difference = checked(request.CountedCashPaisa - expected);
        var hasDifference = difference != 0;
        Guid periodId = Guid.Empty;
        string? journalNumber = null;
        if (hasDifference)
        {
            periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
            journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
        }

        var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        session.ClosedAtUtc = now;
        session.ClosedByUserId = context.Operator.Id;
        session.ExpectedCashPaisa = expected;
        session.CountedCashPaisa = request.CountedCashPaisa;
        session.DifferencePaisa = difference;
        session.Status = CashSessionStatus.Closed;
        var closeNotes = Clean(request.Notes);
        if (closeNotes is not null)
        {
            session.Notes = closeNotes;
        }

        if (hasDifference && journalNumber is not null)
        {
            var cashAccount = PostingSupport.RequireAccount(accounts, AccountCodes.CashInDrawer);
            var overShortAccount = PostingSupport.RequireAccount(accounts, AccountCodes.CashOverShort);
            var amount = Math.Abs(difference);
            var lines = difference > 0
                ? new List<JournalDraftLine>
                {
                    new(cashAccount, amount, 0, Description: "Cash drawer overage"),
                    new(overShortAccount, 0, amount, Description: "Cash over/short")
                }
                : new List<JournalDraftLine>
                {
                    new(overShortAccount, amount, 0, Description: "Cash drawer shortage"),
                    new(cashAccount, 0, amount, Description: "Cash drawer shortage")
                };

            PostingSupport.AddJournal(
                _db,
                context,
                periodId,
                journalNumber,
                DocumentType.CashSession,
                session.Id,
                session.DocumentNumber,
                difference > 0
                    ? $"Cash session {session.DocumentNumber} overage"
                    : $"Cash session {session.DocumentNumber} shortage",
                lines);
        }

        PostingSupport.AddAudit(_db, context, "cash_session.close", nameof(CashSession), session.Id, $"{session.DocumentNumber}: expected {expected}, counted {request.CountedCashPaisa}, difference {difference}");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetCashStatusAsync(cancellationToken);
    }

    public async Task<ExpenseDto> CreateExpenseAsync(CreateExpenseRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var description = Clean(request.Description);
        if (request.AmountPaisa <= 0)
        {
            throw AppException.Validation("amount_invalid", "Expense amount must be greater than zero.");
        }

        if (description is null)
        {
            throw AppException.Validation("description_required", "Expense description is required.");
        }

        if (description.Length > 500)
        {
            throw AppException.Validation("text_too_long", "Expense description is too long.");
        }

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var category = await _db.ExpenseCategories.FirstOrDefaultAsync(
            item => item.Id == request.ExpenseCategoryId && item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive,
            cancellationToken) ?? throw AppException.Validation("expense_category_invalid", "Select an active expense category.");
        var method = await _db.PaymentMethods.FirstOrDefaultAsync(
            item => item.Id == request.PaymentMethodId && item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive,
            cancellationToken) ?? throw AppException.Validation("payment_method_invalid", "Select an active payment method.");
        var cashSession = method.IsCashDrawer
            ? await PostingSupport.GetOpenCashSessionAsync(_db, context.Store.Id, context.Branch.Id, cancellationToken)
            : null;
        var reference = Clean(request.ReferenceNumber);
        if (method.RequiresReference && reference is null)
        {
            throw AppException.Validation("reference_required", $"A reference is required for {method.Name}.");
        }

        if (cashSession is not null)
        {
            await PostingSupport.EnsureCashAvailableAsync(_db, cashSession, request.AmountPaisa, cancellationToken);
        }

        var now = DateTimeOffset.UtcNow;
        var deviceId = await PostingSupport.ResolveDeviceRegistrationIdAsync(_db, context, request.DeviceRegistrationId, cancellationToken);
        if (deviceId is not null)
        {
            _db.CurrentDeviceRegistrationId = deviceId;
        }

        var expenseDate = PostingSupport.ResolveEntryTimestamp(request.ExpenseDateUtc, now);
        var expenseBusinessDate = BusinessTime.ToBusinessDate(expenseDate, context.Store.TimeZoneId);
        var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, expenseBusinessDate, cancellationToken);
        var expenseNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Expense, cancellationToken);
        var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);

        var expense = new Expense
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            DocumentNumber = expenseNumber,
            ExpenseCategoryId = category.Id,
            PaymentMethodId = method.Id,
            CashSessionId = cashSession?.Id,
            ExpenseDateUtc = expenseDate,
            PayeeName = Clean(request.PayeeName),
            ReferenceNumber = reference,
            Description = description,
            AmountPaisa = request.AmountPaisa,
            Status = ExpenseStatus.Posted,
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id,
            RowVersion = 1
        };
        _db.Expenses.Add(expense);

        PostingSupport.AddJournal(
            _db,
            context,
            periodId,
            journalNumber,
            DocumentType.Expense,
            expense.Id,
            expenseNumber,
            $"Expense {expenseNumber} - {description}",
            [
                new JournalDraftLine(category.ExpenseAccountId, request.AmountPaisa, 0, Description: description),
                new JournalDraftLine(method.AccountId, 0, request.AmountPaisa, Description: $"{method.Name} paid")
            ],
            postingDate: expenseBusinessDate);

        if (method.IsCashDrawer && cashSession is not null)
        {
            _db.CashTransactions.Add(new CashTransaction
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                CashRegisterId = cashSession.CashRegisterId,
                CashSessionId = cashSession.Id,
                TransactionType = CashTransactionType.ExpensePayment,
                Direction = CashFlowDirection.Out,
                AmountPaisa = request.AmountPaisa,
                OccurredAtUtc = expenseDate,
                SourceDocumentType = DocumentType.Expense,
                SourceDocumentId = expense.Id,
                SourceDocumentNumber = expenseNumber,
                ExpenseId = expense.Id,
                Description = description,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });
        }

        await NotificationSupport.CreateExpenseAlertAsync(
            _db,
            context,
            expense,
            category.Name,
            method.Name,
            now,
            cancellationToken);
        PostingSupport.AddAudit(_db, context, "expense.post", nameof(Expense), expense.Id, $"{expenseNumber}: {request.AmountPaisa} paisa");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ExpenseDto(
            expense.Id,
            expenseNumber,
            expense.ExpenseDateUtc,
            category.Name,
            method.Name,
            description,
            expense.PayeeName,
            expense.AmountPaisa,
            expense.Status.ToString(),
            expense.ReversalOfExpenseId);
    }

    public async Task<ExpenseDto> ReverseExpenseAsync(Guid id, ReverseExpenseRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reason = Clean(request.Reason);
        if (reason is { Length: > 500 })
        {
            throw AppException.Validation("text_too_long", "Reversal reason is too long.");
        }

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "expenses.reverse", cancellationToken);

        var original = await _db.Expenses.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.NotFound("Expense was not found.");
        if (original.ReversalOfExpenseId is not null)
        {
            throw AppException.Validation("reversal_not_reversible", "A reversal document cannot itself be reversed.");
        }

        if (original.Status != ExpenseStatus.Posted)
        {
            throw AppException.Conflict("expense_not_reversible", "Only a posted expense can be reversed.");
        }

        if (await _db.Expenses.AnyAsync(item => item.ReversalOfExpenseId == original.Id, cancellationToken))
        {
            throw AppException.Conflict("expense_already_reversed", "This expense has already been reversed.");
        }

        var category = await _db.ExpenseCategories.FirstOrDefaultAsync(
            item => item.Id == original.ExpenseCategoryId && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.Conflict("expense_category_missing", "The original expense category no longer exists.");
        var method = await _db.PaymentMethods.FirstOrDefaultAsync(
            item => item.Id == original.PaymentMethodId && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.Conflict("payment_method_missing", "The original payment method no longer exists.");

        var originalJournal = await _db.JournalEntries.FirstOrDefaultAsync(
            item => item.StoreId == context.Store.Id
                    && item.SourceDocumentType == DocumentType.Expense
                    && item.SourceDocumentId == original.Id
                    && item.Status == JournalEntryStatus.Posted,
            cancellationToken) ?? throw AppException.Conflict("expense_journal_missing", "The original expense journal entry was not found.");
        var originalJournalLines = await _db.JournalLines
            .Where(line => line.JournalEntryId == originalJournal.Id)
            .OrderBy(line => line.LineNumber)
            .ToListAsync(cancellationToken);

        CashTransaction? originalCash = null;
        CashSession? cashSession = null;
        if (method.IsCashDrawer)
        {
            originalCash = await _db.CashTransactions.FirstOrDefaultAsync(
                item => item.ExpenseId == original.Id && item.ReversalOfCashTransactionId == null,
                cancellationToken) ?? throw AppException.Conflict("expense_cash_transaction_missing", "The original expense cash movement was not found.");
            cashSession = await PostingSupport.GetOpenCashSessionAsync(_db, context.Store.Id, context.Branch.Id, cancellationToken);
        }

        var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
        var expenseNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Expense, cancellationToken);
        var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var description = reason is null
            ? $"Reversal of {original.DocumentNumber}"
            : $"Reversal of {original.DocumentNumber}: {reason}";
        if (description.Length > 500)
        {
            description = description[..500];
        }

        var reversal = new Expense
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            DocumentNumber = expenseNumber,
            ExpenseCategoryId = original.ExpenseCategoryId,
            PaymentMethodId = original.PaymentMethodId,
            CashSessionId = cashSession?.Id,
            ExpenseDateUtc = now,
            PayeeName = original.PayeeName,
            ReferenceNumber = original.ReferenceNumber,
            Description = description,
            AmountPaisa = original.AmountPaisa,
            Status = ExpenseStatus.Posted,
            ReversalOfExpenseId = original.Id,
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id,
            RowVersion = 1
        };
        _db.Expenses.Add(reversal);

        original.Status = ExpenseStatus.Reversed;
        originalJournal.Status = JournalEntryStatus.Reversed;

        var reversalJournal = PostingSupport.AddJournal(
            _db,
            context,
            periodId,
            journalNumber,
            DocumentType.Expense,
            reversal.Id,
            expenseNumber,
            $"Expense reversal {expenseNumber} for {original.DocumentNumber}",
            PostingSupport.ReverseJournalLines(originalJournalLines, "Expense reversal"),
            originalJournal.Id);

        if (method.IsCashDrawer && cashSession is not null && originalCash is not null)
        {
            _db.CashTransactions.Add(new CashTransaction
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                CashRegisterId = cashSession.CashRegisterId,
                CashSessionId = cashSession.Id,
                TransactionType = CashTransactionType.ExpenseReversal,
                Direction = originalCash.Direction == CashFlowDirection.Out ? CashFlowDirection.In : CashFlowDirection.Out,
                AmountPaisa = original.AmountPaisa,
                OccurredAtUtc = now,
                SourceDocumentType = DocumentType.Expense,
                SourceDocumentId = reversal.Id,
                SourceDocumentNumber = expenseNumber,
                ExpenseId = reversal.Id,
                Description = description,
                ReversalOfCashTransactionId = originalCash.Id,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });
        }

        PostingSupport.AddAudit(_db, context, "expense.reverse", nameof(Expense), reversal.Id, $"{expenseNumber} reverses {original.DocumentNumber}: {original.AmountPaisa} paisa");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _ = reversalJournal;
        return new ExpenseDto(
            reversal.Id,
            expenseNumber,
            reversal.ExpenseDateUtc,
            category.Name,
            method.Name,
            description,
            reversal.PayeeName,
            reversal.AmountPaisa,
            reversal.Status.ToString(),
            reversal.ReversalOfExpenseId);
    }

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
