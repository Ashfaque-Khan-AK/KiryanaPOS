using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

public sealed class PartyService : IPartyService
{
    private readonly KiryanaDbContext _db;
    private readonly INumberSequenceAllocator _allocator;

    public PartyService(KiryanaDbContext db, INumberSequenceAllocator allocator)
    {
        _db = db;
        _allocator = allocator;
    }

    public async Task<IReadOnlyList<CustomerDto>> GetCustomersAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        return await _db.Customers
            .Where(customer => customer.StoreId == context.Store.Id && !customer.IsDeleted)
            .OrderBy(customer => customer.Name)
            .Select(customer => new CustomerDto(
                customer.Id,
                customer.Code,
                customer.Name,
                customer.Phone,
                customer.AddressLine1,
                customer.CreditLimitPaisa,
                customer.BalancePaisa,
                customer.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<CustomerDto> SaveCustomerAsync(SavePartyRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidatePartyRequest(request);

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var name = request.Name.Trim();
        var phone = Clean(request.Phone);
        var address = Clean(request.Address);

        var allCodes = await _db.Customers
            .Where(item => item.StoreId == context.Store.Id)
            .Select(item => new { item.Id, item.Code })
            .ToListAsync(cancellationToken);

        Customer customer;
        if (request.Id is null)
        {
            var code = Clean(request.Code)?.ToUpperInvariant() ?? GenerateNextCode("CUS-", allCodes.Select(item => item.Code));
            if (code.Length > 32)
            {
                throw AppException.Validation("code_invalid", "Customer code may not exceed 32 characters.");
            }

            if (allCodes.Any(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase)))
            {
                throw AppException.Conflict("code_duplicate", $"Customer code '{code}' is already in use.");
            }

            customer = new Customer
            {
                StoreId = context.Store.Id,
                Code = code,
                Name = name,
                Phone = phone,
                AddressLine1 = address,
                CreditLimitPaisa = request.CreditLimitPaisa,
                BalancePaisa = 0,
                IsActive = request.IsActive,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id,
                RowVersion = 1
            };
            _db.Customers.Add(customer);
        }
        else
        {
            customer = await _db.Customers.FirstOrDefaultAsync(
                item => item.Id == request.Id.Value && item.StoreId == context.Store.Id && !item.IsDeleted,
                cancellationToken) ?? throw AppException.NotFound("Customer was not found.");

            var code = Clean(request.Code)?.ToUpperInvariant() ?? customer.Code;
            if (code.Length > 32)
            {
                throw AppException.Validation("code_invalid", "Customer code may not exceed 32 characters.");
            }

            if (allCodes.Any(item => item.Id != customer.Id && string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase)))
            {
                throw AppException.Conflict("code_duplicate", $"Customer code '{code}' is already in use.");
            }

            customer.Code = code;
            customer.Name = name;
            customer.Phone = phone;
            customer.AddressLine1 = address;
            customer.CreditLimitPaisa = request.CreditLimitPaisa;
            customer.IsActive = request.IsActive;
            customer.UpdatedAtUtc = now;
            customer.UpdatedByUserId = context.Operator.Id;
        }

        PostingSupport.AddAudit(_db, context, request.Id is null ? "customer.create" : "customer.update", nameof(Customer), customer.Id, customer.Name);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new CustomerDto(
            customer.Id,
            customer.Code,
            customer.Name,
            customer.Phone,
            customer.AddressLine1,
            customer.CreditLimitPaisa,
            customer.BalancePaisa,
            customer.IsActive);
    }

    public async Task<PartyPaymentResultDto> ReceiveCustomerPaymentAsync(PartyPaymentRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidatePaymentRequest(request);

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var customer = await _db.Customers.FirstOrDefaultAsync(
            item => item.Id == request.PartyId && item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive,
            cancellationToken) ?? throw AppException.NotFound("Customer was not found.");
        var method = await GetPaymentMethodAsync(context, request.PaymentMethodId, cancellationToken);
        var cashSession = method.IsCashDrawer
            ? await PostingSupport.GetOpenCashSessionAsync(_db, context.Store.Id, context.Branch.Id, cancellationToken)
            : null;
        var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
        var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);

        var paymentNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Payment, cancellationToken);
        var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var newBalance = checked(customer.BalancePaisa - request.AmountPaisa);

        var payment = new Payment
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            DocumentNumber = paymentNumber,
            Purpose = PaymentPurpose.CustomerReceipt,
            Direction = PaymentDirection.MoneyIn,
            PaymentMethodId = method.Id,
            AmountPaisa = request.AmountPaisa,
            PaidAtUtc = now,
            CashSessionId = cashSession?.Id,
            CustomerId = customer.Id,
            ReferenceNumber = Clean(request.ReferenceNumber),
            Notes = Clean(request.Notes),
            Status = PaymentStatus.Posted,
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id,
            RowVersion = 1
        };
        _db.Payments.Add(payment);

        var journal = PostingSupport.AddJournal(
            _db,
            context,
            periodId,
            journalNumber,
            DocumentType.Payment,
            payment.Id,
            payment.DocumentNumber,
            $"Customer receipt - {customer.Name}",
            [
                new JournalDraftLine(method.AccountId, request.AmountPaisa, 0, Description: "Tender received"),
                new JournalDraftLine(
                    PostingSupport.RequireAccount(accounts, AccountCodes.AccountsReceivable),
                    0,
                    request.AmountPaisa,
                    CustomerId: customer.Id,
                    Description: "Customer account credit")
            ])!;

        _db.CustomerLedgerEntries.Add(new CustomerLedgerEntry
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            CustomerId = customer.Id,
            EntryDateUtc = now,
            EntryType = CustomerLedgerEntryType.PaymentReceived,
            DebitPaisa = 0,
            CreditPaisa = request.AmountPaisa,
            BalanceAfterPaisa = newBalance,
            DocumentType = DocumentType.Payment,
            DocumentId = payment.Id,
            DocumentNumber = payment.DocumentNumber,
            PaymentId = payment.Id,
            JournalEntryId = journal.Id,
            Notes = Clean(request.Notes),
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id
        });

        customer.BalancePaisa = newBalance;
        customer.UpdatedAtUtc = now;
        customer.UpdatedByUserId = context.Operator.Id;

        if (cashSession is not null)
        {
            AddCashTransaction(
                context,
                cashSession,
                CashTransactionType.CustomerReceipt,
                CashFlowDirection.In,
                request.AmountPaisa,
                method,
                payment,
                DocumentType.Payment,
                payment.Id,
                payment.DocumentNumber,
                now,
                $"Customer receipt - {customer.Name}");
        }

        PostingSupport.AddAudit(_db, context, "customer.receipt", nameof(Customer), customer.Id, $"{payment.DocumentNumber}: {request.AmountPaisa} paisa");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new PartyPaymentResultDto(payment.Id, payment.DocumentNumber, payment.AmountPaisa, customer.BalancePaisa, payment.PaidAtUtc);
    }

    public async Task<IReadOnlyList<SupplierDto>> GetSuppliersAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        return await _db.Suppliers
            .Where(supplier => supplier.StoreId == context.Store.Id && !supplier.IsDeleted)
            .OrderBy(supplier => supplier.Name)
            .Select(supplier => new SupplierDto(
                supplier.Id,
                supplier.Code,
                supplier.Name,
                supplier.Phone,
                supplier.AddressLine1,
                supplier.CreditLimitPaisa,
                supplier.BalancePaisa,
                supplier.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<SupplierDto> SaveSupplierAsync(SavePartyRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidatePartyRequest(request);

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var name = request.Name.Trim();
        var phone = Clean(request.Phone);
        var address = Clean(request.Address);

        var allCodes = await _db.Suppliers
            .Where(item => item.StoreId == context.Store.Id)
            .Select(item => new { item.Id, item.Code })
            .ToListAsync(cancellationToken);

        Supplier supplier;
        if (request.Id is null)
        {
            var code = Clean(request.Code)?.ToUpperInvariant() ?? GenerateNextCode("SUP-", allCodes.Select(item => item.Code));
            if (code.Length > 32)
            {
                throw AppException.Validation("code_invalid", "Supplier code may not exceed 32 characters.");
            }

            if (allCodes.Any(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase)))
            {
                throw AppException.Conflict("code_duplicate", $"Supplier code '{code}' is already in use.");
            }

            supplier = new Supplier
            {
                StoreId = context.Store.Id,
                Code = code,
                Name = name,
                Phone = phone,
                AddressLine1 = address,
                CreditLimitPaisa = request.CreditLimitPaisa,
                BalancePaisa = 0,
                IsActive = request.IsActive,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id,
                RowVersion = 1
            };
            _db.Suppliers.Add(supplier);
        }
        else
        {
            supplier = await _db.Suppliers.FirstOrDefaultAsync(
                item => item.Id == request.Id.Value && item.StoreId == context.Store.Id && !item.IsDeleted,
                cancellationToken) ?? throw AppException.NotFound("Supplier was not found.");

            var code = Clean(request.Code)?.ToUpperInvariant() ?? supplier.Code;
            if (code.Length > 32)
            {
                throw AppException.Validation("code_invalid", "Supplier code may not exceed 32 characters.");
            }

            if (allCodes.Any(item => item.Id != supplier.Id && string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase)))
            {
                throw AppException.Conflict("code_duplicate", $"Supplier code '{code}' is already in use.");
            }

            supplier.Code = code;
            supplier.Name = name;
            supplier.Phone = phone;
            supplier.AddressLine1 = address;
            supplier.CreditLimitPaisa = request.CreditLimitPaisa;
            supplier.IsActive = request.IsActive;
            supplier.UpdatedAtUtc = now;
            supplier.UpdatedByUserId = context.Operator.Id;
        }

        PostingSupport.AddAudit(_db, context, request.Id is null ? "supplier.create" : "supplier.update", nameof(Supplier), supplier.Id, supplier.Name);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new SupplierDto(
            supplier.Id,
            supplier.Code,
            supplier.Name,
            supplier.Phone,
            supplier.AddressLine1,
            supplier.CreditLimitPaisa,
            supplier.BalancePaisa,
            supplier.IsActive);
    }

    public async Task<PartyPaymentResultDto> PaySupplierAsync(PartyPaymentRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidatePaymentRequest(request);

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var supplier = await _db.Suppliers.FirstOrDefaultAsync(
            item => item.Id == request.PartyId && item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive,
            cancellationToken) ?? throw AppException.NotFound("Supplier was not found.");
        var method = await GetPaymentMethodAsync(context, request.PaymentMethodId, cancellationToken);
        var cashSession = method.IsCashDrawer
            ? await PostingSupport.GetOpenCashSessionAsync(_db, context.Store.Id, context.Branch.Id, cancellationToken)
            : null;
        if (cashSession is not null)
        {
            await PostingSupport.EnsureCashAvailableAsync(_db, cashSession, request.AmountPaisa, cancellationToken);
        }

        var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
        var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);

        var paymentNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Payment, cancellationToken);
        var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var newBalance = checked(supplier.BalancePaisa - request.AmountPaisa);

        var payment = new Payment
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            DocumentNumber = paymentNumber,
            Purpose = PaymentPurpose.SupplierPayment,
            Direction = PaymentDirection.MoneyOut,
            PaymentMethodId = method.Id,
            AmountPaisa = request.AmountPaisa,
            PaidAtUtc = now,
            CashSessionId = cashSession?.Id,
            SupplierId = supplier.Id,
            ReferenceNumber = Clean(request.ReferenceNumber),
            Notes = Clean(request.Notes),
            Status = PaymentStatus.Posted,
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id,
            RowVersion = 1
        };
        _db.Payments.Add(payment);

        var journal = PostingSupport.AddJournal(
            _db,
            context,
            periodId,
            journalNumber,
            DocumentType.Payment,
            payment.Id,
            payment.DocumentNumber,
            $"Supplier payment - {supplier.Name}",
            [
                new JournalDraftLine(
                    PostingSupport.RequireAccount(accounts, AccountCodes.AccountsPayable),
                    request.AmountPaisa,
                    0,
                    SupplierId: supplier.Id,
                    Description: "Supplier account debit"),
                new JournalDraftLine(method.AccountId, 0, request.AmountPaisa, Description: "Tender paid")
            ])!;

        _db.SupplierLedgerEntries.Add(new SupplierLedgerEntry
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            SupplierId = supplier.Id,
            EntryDateUtc = now,
            EntryType = SupplierLedgerEntryType.PaymentMade,
            DebitPaisa = request.AmountPaisa,
            CreditPaisa = 0,
            BalanceAfterPaisa = newBalance,
            DocumentType = DocumentType.Payment,
            DocumentId = payment.Id,
            DocumentNumber = payment.DocumentNumber,
            PaymentId = payment.Id,
            JournalEntryId = journal.Id,
            Notes = Clean(request.Notes),
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id
        });

        supplier.BalancePaisa = newBalance;
        supplier.UpdatedAtUtc = now;
        supplier.UpdatedByUserId = context.Operator.Id;

        if (cashSession is not null)
        {
            AddCashTransaction(
                context,
                cashSession,
                CashTransactionType.SupplierPayment,
                CashFlowDirection.Out,
                request.AmountPaisa,
                method,
                payment,
                DocumentType.Payment,
                payment.Id,
                payment.DocumentNumber,
                now,
                $"Supplier payment - {supplier.Name}");
        }

        PostingSupport.AddAudit(_db, context, "supplier.payment", nameof(Supplier), supplier.Id, $"{payment.DocumentNumber}: {request.AmountPaisa} paisa");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new PartyPaymentResultDto(payment.Id, payment.DocumentNumber, payment.AmountPaisa, supplier.BalancePaisa, payment.PaidAtUtc);
    }

    private async Task<PaymentMethod> GetPaymentMethodAsync(PostingContext context, Guid methodId, CancellationToken cancellationToken)
    {
        return await _db.PaymentMethods.FirstOrDefaultAsync(
            item => item.Id == methodId
                    && item.StoreId == context.Store.Id
                    && !item.IsDeleted
                    && item.IsActive,
            cancellationToken) ?? throw AppException.Validation("payment_method_invalid", "Select an active payment method.");
    }

    private void AddCashTransaction(
        PostingContext context,
        CashSession session,
        CashTransactionType transactionType,
        CashFlowDirection direction,
        long amountPaisa,
        PaymentMethod method,
        Payment payment,
        DocumentType sourceType,
        Guid sourceId,
        string sourceNumber,
        DateTimeOffset now,
        string description)
    {
        if (!method.IsCashDrawer)
        {
            return;
        }

        _db.CashTransactions.Add(new CashTransaction
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            CashRegisterId = session.CashRegisterId,
            CashSessionId = session.Id,
            TransactionType = transactionType,
            Direction = direction,
            AmountPaisa = amountPaisa,
            OccurredAtUtc = now,
            SourceDocumentType = sourceType,
            SourceDocumentId = sourceId,
            SourceDocumentNumber = sourceNumber,
            PaymentId = payment.Id,
            Description = description,
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id
        });
    }

    private static void ValidatePartyRequest(SavePartyRequest request)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            throw AppException.Validation("party_name_required", "Name is required.");
        }

        if (name.Length > 160)
        {
            throw AppException.Validation("text_too_long", "Name may not exceed 160 characters.");
        }

        if (request.CreditLimitPaisa < 0)
        {
            throw AppException.Validation("credit_limit_invalid", "Credit limit cannot be negative.");
        }

        if ((request.Phone?.Trim().Length ?? 0) > 32 || (request.Address?.Trim().Length ?? 0) > 256)
        {
            throw AppException.Validation("text_too_long", "Phone or address is too long.");
        }
    }

    private static void ValidatePaymentRequest(PartyPaymentRequest request)
    {
        if (request.AmountPaisa <= 0)
        {
            throw AppException.Validation("payment_amount_invalid", "Payment amount must be greater than zero.");
        }
    }

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static string GenerateNextCode(string prefix, IEnumerable<string> existingCodes)
    {
        var codes = existingCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var max = 0;
        foreach (var code in codes)
        {
            if (code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(code.AsSpan(prefix.Length), out var number))
            {
                max = Math.Max(max, number);
            }
        }

        string candidate;
        do
        {
            max++;
            candidate = $"{prefix}{max:D4}";
        }
        while (codes.Contains(candidate));

        return candidate;
    }
}
