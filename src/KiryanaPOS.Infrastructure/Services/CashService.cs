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

        var registerName = openSession is not null
            ? await _db.CashRegisters.Where(register => register.Id == openSession.CashRegisterId).Select(register => register.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        registerName ??= await _db.CashRegisters
            .Where(register => register.BranchId == context.Branch.Id && !register.IsDeleted)
            .OrderBy(register => register.Code)
            .Select(register => register.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        long expectedCash = openSession is not null
            ? await PostingSupport.ExpectedCashAsync(_db, openSession, cancellationToken)
            : 0;

        var transactionsQuery = _db.CashTransactions.Where(item => item.BranchId == context.Branch.Id);
        transactionsQuery = openSession is not null
            ? transactionsQuery.Where(item => item.CashSessionId == openSession.Id)
            : transactionsQuery;
        var transactions = await transactionsQuery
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
            .ToListAsync(cancellationToken);

        var categories = await _db.ExpenseCategories
            .Where(category => category.StoreId == context.Store.Id && !category.IsDeleted && category.IsActive)
            .OrderBy(category => category.Code)
            .Select(category => new ExpenseCategoryDto(category.Id, category.Code, category.Name))
            .ToListAsync(cancellationToken);

        var expenses = await _db.Expenses
            .Where(expense => expense.StoreId == context.Store.Id && expense.Status == ExpenseStatus.Posted)
            .OrderByDescending(expense => expense.ExpenseDateUtc)
            .ThenByDescending(expense => expense.Id)
            .Take(100)
            .ToListAsync(cancellationToken);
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
            expense.Status.ToString())).ToList();

        return new CashStatusDto(
            openSession is not null,
            openSession?.Id,
            openSession?.DocumentNumber,
            openSession?.OpenedAtUtc,
            openSession?.OpeningFloatPaisa ?? 0,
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

        var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
        var expenseNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Expense, cancellationToken);
        var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var expense = new Expense
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            DocumentNumber = expenseNumber,
            ExpenseCategoryId = category.Id,
            PaymentMethodId = method.Id,
            CashSessionId = cashSession?.Id,
            ExpenseDateUtc = now,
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
            ]);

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
                OccurredAtUtc = now,
                SourceDocumentType = DocumentType.Expense,
                SourceDocumentId = expense.Id,
                SourceDocumentNumber = expenseNumber,
                ExpenseId = expense.Id,
                Description = description,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });
        }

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
            expense.Status.ToString());
    }

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
