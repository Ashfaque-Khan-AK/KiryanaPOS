using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Application.Purchasing;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Inventory;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Domain.Purchasing;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

public sealed class PurchasingService : IPurchasingService
{
    private readonly KiryanaDbContext _db;
    private readonly INumberSequenceAllocator _allocator;

    public PurchasingService(KiryanaDbContext db, INumberSequenceAllocator allocator)
    {
        _db = db;
        _allocator = allocator;
    }

    public async Task<IReadOnlyList<PurchaseListItemDto>> GetPurchasesAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        return await _db.Purchases
            .Where(purchase => purchase.StoreId == context.Store.Id)
            .OrderByDescending(purchase => purchase.PurchaseDateUtc)
            .ThenByDescending(purchase => purchase.Id)
            .Take(250)
            .Select(purchase => new PurchaseListItemDto(
                purchase.Id,
                purchase.DocumentNumber,
                purchase.SupplierInvoiceNumber,
                purchase.PurchaseDateUtc,
                _db.Suppliers.Where(supplier => supplier.Id == purchase.SupplierId).Select(supplier => supplier.Name).FirstOrDefault() ?? string.Empty,
                purchase.GrandTotalPaisa,
                purchase.PaidTotalPaisa,
                purchase.CreditPaisa,
                purchase.Status.ToString(),
                _db.PurchaseItems.Count(item => item.PurchaseId == purchase.Id)))
            .ToListAsync(cancellationToken);
    }

    public async Task<PurchaseDetailDto> GetPurchaseAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var purchase = await _db.Purchases.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.NotFound("Purchase was not found.");
        var supplier = await _db.Suppliers.FirstOrDefaultAsync(item => item.Id == purchase.SupplierId, cancellationToken);
        var items = await _db.PurchaseItems
            .Where(item => item.PurchaseId == purchase.Id)
            .OrderBy(item => item.LineNumber)
            .ToListAsync(cancellationToken);
        var returnIds = await _db.PurchaseReturns
            .Where(item => item.OriginalPurchaseId == purchase.Id && item.Status == ReturnStatus.Posted && item.ReversalOfPurchaseReturnId == null)
            .Select(item => item.Id).ToArrayAsync(cancellationToken);
        var returnedQuantities = returnIds.Length == 0
            ? new Dictionary<Guid, long>()
            : await _db.PurchaseReturnItems.Where(item => returnIds.Contains(item.PurchaseReturnId))
                .GroupBy(item => item.PurchaseItemId).Select(group => new { Id = group.Key, Quantity = group.Sum(item => item.QuantityMilli) })
                .ToDictionaryAsync(item => item.Id, item => item.Quantity, cancellationToken);
        var payments = await _db.Payments
            .Where(item => item.PurchaseId == purchase.Id)
            .OrderBy(item => item.PaidAtUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var methodIds = payments.Select(item => item.PaymentMethodId).Distinct().ToList();
        var methods = await _db.PaymentMethods
            .Where(item => methodIds.Contains(item.Id))
            .Select(item => new { item.Id, item.Name, item.IsCashDrawer })
            .ToDictionaryAsync(item => item.Id, cancellationToken);

        return new PurchaseDetailDto(
            purchase.Id,
            purchase.DocumentNumber,
            purchase.SupplierInvoiceNumber,
            purchase.PurchaseDateUtc,
            purchase.SupplierId,
            supplier?.Name ?? string.Empty,
            purchase.Status.ToString(),
            purchase.GrossTotalPaisa,
            purchase.LineDiscountTotalPaisa,
            purchase.InvoiceDiscountPaisa,
            purchase.TaxTotalPaisa,
            purchase.GrandTotalPaisa,
            purchase.PaidTotalPaisa,
            purchase.AdvanceAppliedPaisa,
            purchase.CreditPaisa,
            purchase.Notes,
            items.Select(item => new PurchaseDetailItemDto(
                item.Id,
                item.LineNumber,
                item.ProductId,
                item.ProductNameSnapshot,
                item.UnitNameSnapshot,
                item.QuantityMilli,
                item.UnitCostPaisa,
                item.LineDiscountPaisa,
                item.NetCostPaisa,
                item.TaxPaisa,
                item.LineTotalPaisa,
                item.BaseUnitCostMicroPaisa,
                returnedQuantities.GetValueOrDefault(item.Id),
                Math.Max(0, item.QuantityMilli - returnedQuantities.GetValueOrDefault(item.Id)))).ToList(),
            payments.Select(item =>
            {
                methods.TryGetValue(item.PaymentMethodId, out var method);
                return new PaymentDetailDto(
                    item.Id,
                    item.DocumentNumber,
                    item.Purpose.ToString(),
                    method?.Name ?? "Payment method",
                    method?.IsCashDrawer ?? false,
                    item.AmountPaisa,
                    item.TenderedAmountPaisa,
                    item.ReferenceNumber,
                    item.PaidAtUtc);
            }).ToList());
    }

    public async Task<PurchaseDetailDto> CreatePurchaseAsync(CreatePurchaseRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Items is null || request.Items.Count == 0)
        {
            throw AppException.Validation("empty_purchase", "A purchase must contain at least one line.");
        }

        if (request.InvoiceDiscountPaisa < 0)
        {
            throw AppException.Validation("discount_invalid", "Invoice discount cannot be negative.");
        }

        var tenders = request.Payments ?? [];
        if (tenders.Any(tender => tender.AmountPaisa <= 0))
        {
            throw AppException.Validation("payment_amount_invalid", "Every payment amount must be greater than zero.");
        }

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var supplier = await _db.Suppliers.FirstOrDefaultAsync(
            item => item.Id == request.SupplierId && item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive,
            cancellationToken) ?? throw AppException.Validation("supplier_invalid", "Select an active supplier.");

        var supplierInvoiceNumber = Clean(request.SupplierInvoiceNumber);
        if (supplierInvoiceNumber is not null
            && await _db.Purchases.AnyAsync(
                item => item.StoreId == context.Store.Id
                        && item.SupplierId == supplier.Id
                        && item.SupplierInvoiceNumber == supplierInvoiceNumber,
                cancellationToken))
        {
            throw AppException.Conflict("supplier_invoice_duplicate", $"Supplier invoice '{supplierInvoiceNumber}' has already been recorded for {supplier.Name}.");
        }

        var resolvedLines = await ResolvePurchaseLinesAsync(context, request, cancellationToken);
        var calculation = PurchaseCalculator.Calculate(
            resolvedLines.Select(line => new PurchaseCalculationLine(
                line.QuantityMilli,
                line.UnitCostPaisa,
                line.LineDiscountPaisa,
                line.Product.TaxRateBasisPoints)).ToList(),
            request.InvoiceDiscountPaisa);

        var paidTotal = checked(tenders.Sum(tender => tender.AmountPaisa));
        if (paidTotal > calculation.GrandTotalPaisa)
        {
            throw AppException.Validation("payment_exceeds_total", "Payments cannot exceed the purchase total.");
        }

        var methodIds = tenders.Select(tender => tender.PaymentMethodId).Distinct().ToList();
        var methods = await _db.PaymentMethods
            .Where(method => methodIds.Contains(method.Id) && method.StoreId == context.Store.Id && !method.IsDeleted && method.IsActive)
            .ToDictionaryAsync(method => method.Id, cancellationToken);
        var resolvedTenders = new List<ResolvedTender>(tenders.Count);
        foreach (var tender in tenders)
        {
            if (!methods.TryGetValue(tender.PaymentMethodId, out var method))
            {
                throw AppException.Validation("payment_method_invalid", "Select an active payment method.");
            }

            var reference = Clean(tender.ReferenceNumber);
            if (method.RequiresReference && reference is null)
            {
                throw AppException.Validation("reference_required", $"A reference is required for {method.Name}.");
            }

            if (tender.TenderedAmountPaisa is not null)
            {
                throw AppException.Validation("tender_not_supported", "Supplier payments do not carry a cash tendered amount or change.");
            }

            resolvedTenders.Add(new ResolvedTender(tender, method, reference));
        }

        var usesCashDrawer = resolvedTenders.Any(tender => tender.Method.IsCashDrawer);
        CashSession? cashSession = usesCashDrawer
            ? await PostingSupport.GetOpenCashSessionAsync(_db, context.Store.Id, context.Branch.Id, cancellationToken)
            : null;
        if (cashSession is not null)
        {
            var cashPaid = checked(resolvedTenders
                .Where(tender => tender.Method.IsCashDrawer)
                .Sum(tender => tender.Request.AmountPaisa));
            await PostingSupport.EnsureCashAvailableAsync(_db, cashSession, cashPaid, cancellationToken);
        }

        var due = checked(calculation.GrandTotalPaisa - paidTotal);
        var availableAdvance = Math.Max(0, -supplier.BalancePaisa);
        var advanceApplied = Math.Min(availableAdvance, due);
        var credit = checked(due - advanceApplied);
        if (credit > 0)
        {
            var projectedBalance = checked(supplier.BalancePaisa + calculation.GrandTotalPaisa - paidTotal);
            if (projectedBalance > supplier.CreditLimitPaisa)
            {
                throw AppException.Validation("credit_limit_exceeded", $"Supplier credit limit exceeded for {supplier.Name}. Increase the limit or pay more now.");
            }
        }

        var productIds = resolvedLines.Select(line => line.Product.Id).Distinct().ToList();
        var balances = await _db.StockBalances
            .Where(balance => balance.BranchId == context.Branch.Id && productIds.Contains(balance.ProductId))
            .ToDictionaryAsync(balance => balance.ProductId, cancellationToken);

        var costPlans = new List<PurchaseCostPlan>(resolvedLines.Count);
        for (var index = 0; index < resolvedLines.Count; index++)
        {
            var line = resolvedLines[index];
            var carrying = calculation.Lines[index].CarryingCostPaisa;
            var baseUnitCostMicro = ComputeBaseUnitCostMicro(carrying, line.BaseQuantityMilli);
            if (!balances.TryGetValue(line.Product.Id, out var balance))
            {
                balance = new StockBalance
                {
                    BranchId = context.Branch.Id,
                    ProductId = line.Product.Id,
                    QuantityMilli = 0,
                    AverageCostMicroPaisa = 0,
                    UpdatedAtUtc = now,
                    RowVersion = 1
                };
                _db.StockBalances.Add(balance);
                balances[line.Product.Id] = balance;
            }

            var newAverage = WeightedAverageCost.ApplyReceipt(
                balance.QuantityMilli,
                balance.AverageCostMicroPaisa,
                line.BaseQuantityMilli,
                carrying);
            var afterQuantity = checked(balance.QuantityMilli + line.BaseQuantityMilli);
            costPlans.Add(new PurchaseCostPlan(baseUnitCostMicro, newAverage, afterQuantity));
            balance.QuantityMilli = afterQuantity;
            balance.AverageCostMicroPaisa = newAverage;
            balance.UpdatedAtUtc = now;
        }

        var hasPurchaseJournal = calculation.GrandTotalPaisa > 0;
        Guid periodId = Guid.Empty;
        if (hasPurchaseJournal || resolvedTenders.Count > 0)
        {
            periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
        }

        var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);
        var purchaseNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Purchase, cancellationToken);
        var purchaseJournalNumber = hasPurchaseJournal
            ? await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken)
            : null;
        var tenderNumbers = new List<(string PaymentNumber, string JournalNumber)>(resolvedTenders.Count);
        foreach (var _ in resolvedTenders)
        {
            var paymentNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Payment, cancellationToken);
            var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
            tenderNumbers.Add((paymentNumber, journalNumber));
        }

        var purchase = new Purchase
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            DocumentNumber = purchaseNumber,
            SupplierId = supplier.Id,
            SupplierInvoiceNumber = supplierInvoiceNumber,
            PurchaseDateUtc = now,
            ReceivedAtUtc = now,
            Status = PurchaseStatus.Posted,
            GrossTotalPaisa = calculation.GrossTotalPaisa,
            LineDiscountTotalPaisa = calculation.LineDiscountTotalPaisa,
            InvoiceDiscountPaisa = calculation.InvoiceDiscountPaisa,
            TaxTotalPaisa = calculation.TaxTotalPaisa,
            GrandTotalPaisa = calculation.GrandTotalPaisa,
            PaidTotalPaisa = paidTotal,
            AdvanceAppliedPaisa = advanceApplied,
            CreditPaisa = credit,
            Notes = Clean(request.Notes),
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id,
            RowVersion = 1
        };
        _db.Purchases.Add(purchase);

        for (var index = 0; index < resolvedLines.Count; index++)
        {
            var line = resolvedLines[index];
            var calc = calculation.Lines[index];
            var plan = costPlans[index];
            ProductBatch? batch = null;
            if (line.Product.IsBatchTracked)
            {
                batch = await BatchSupport.GetOrCreateForReceiptAsync(
                    _db,
                    context.Branch.Id,
                    line.Product,
                    line.BatchNumber,
                    line.ManufacturingDate,
                    line.ExpiryDate,
                    now,
                    context.Operator.Id,
                    cancellationToken);
                BatchSupport.Receive(batch, line.BaseQuantityMilli, now, context.Operator.Id);
            }

            var item = new PurchaseItem
            {
                PurchaseId = purchase.Id,
                LineNumber = index + 1,
                ProductId = line.Product.Id,
                ProductUnitId = line.ProductUnit.Id,
                ProductBatchId = batch?.Id,
                ProductNameSnapshot = line.Product.Name,
                UnitNameSnapshot = line.Unit.Name,
                ConversionNumerator = line.ProductUnit.ConversionNumerator,
                ConversionDenominator = line.ProductUnit.ConversionDenominator,
                QuantityMilli = line.QuantityMilli,
                BaseQuantityMilli = line.BaseQuantityMilli,
                UnitCostPaisa = line.UnitCostPaisa,
                GrossCostPaisa = calc.GrossCostPaisa,
                LineDiscountPaisa = calc.LineDiscountPaisa,
                NetCostPaisa = calc.NetCostPaisa,
                TaxPaisa = calc.TaxPaisa,
                LineTotalPaisa = calc.LineTotalPaisa,
                BaseUnitCostMicroPaisa = plan.BaseUnitCostMicroPaisa,
            };
            _db.PurchaseItems.Add(item);

            _db.StockMovements.Add(new StockMovement
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                ProductId = line.Product.Id,
                ProductBatchId = batch?.Id,
                MovementType = StockMovementType.Purchase,
                QuantityInMilli = line.BaseQuantityMilli,
                QuantityOutMilli = 0,
                UnitCostMicroPaisa = plan.BaseUnitCostMicroPaisa,
                TotalCostPaisa = calc.CarryingCostPaisa,
                BalanceAfterMilli = plan.BalanceAfterMilli,
                SourceDocumentType = DocumentType.Purchase,
                SourceDocumentId = purchase.Id,
                SourceDocumentNumber = purchaseNumber,
                SourceLineId = item.Id,
                OccurredAtUtc = now,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });
        }

        var accountsPayableId = PostingSupport.RequireAccount(accounts, AccountCodes.AccountsPayable);
        JournalEntry? purchaseJournal = null;
        if (purchaseJournalNumber is not null)
        {
            purchaseJournal = PostingSupport.AddJournal(
                _db,
                context,
                periodId,
                purchaseJournalNumber,
                DocumentType.Purchase,
                purchase.Id,
                purchaseNumber,
                $"Purchase {purchaseNumber}",
                [
                    new JournalDraftLine(
                        PostingSupport.RequireAccount(accounts, AccountCodes.Inventory),
                        purchase.GrandTotalPaisa,
                        0,
                        Description: "Inventory received"),
                    new JournalDraftLine(
                        accountsPayableId,
                        0,
                        purchase.GrandTotalPaisa,
                        SupplierId: supplier.Id,
                        Description: "Supplier payable")
                ]);
        }

        long supplierRunningBalance = supplier.BalancePaisa;
        if (purchase.GrandTotalPaisa > 0)
        {
            supplierRunningBalance = checked(supplierRunningBalance + purchase.GrandTotalPaisa);
            _db.SupplierLedgerEntries.Add(new SupplierLedgerEntry
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                SupplierId = supplier.Id,
                EntryDateUtc = now,
                EntryType = SupplierLedgerEntryType.CreditPurchase,
                DebitPaisa = 0,
                CreditPaisa = purchase.GrandTotalPaisa,
                BalanceAfterPaisa = supplierRunningBalance,
                DocumentType = DocumentType.Purchase,
                DocumentId = purchase.Id,
                DocumentNumber = purchaseNumber,
                JournalEntryId = purchaseJournal?.Id,
                Notes = $"Purchase {purchaseNumber}",
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });
        }

        for (var index = 0; index < resolvedTenders.Count; index++)
        {
            var tender = resolvedTenders[index];
            var (paymentNumber, journalNumber) = tenderNumbers[index];
            var isCash = tender.Method.IsCashDrawer;
            var payment = new Payment
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                DocumentNumber = paymentNumber,
                Purpose = PaymentPurpose.SupplierPayment,
                Direction = PaymentDirection.MoneyOut,
                PaymentMethodId = tender.Method.Id,
                AmountPaisa = tender.Request.AmountPaisa,
                PaidAtUtc = now,
                CashSessionId = isCash ? cashSession?.Id : null,
                SupplierId = supplier.Id,
                PurchaseId = purchase.Id,
                ReferenceNumber = tender.ReferenceNumber,
                Status = PaymentStatus.Posted,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id,
                RowVersion = 1
            };
            _db.Payments.Add(payment);

            var paymentJournal = PostingSupport.AddJournal(
                _db,
                context,
                periodId,
                journalNumber,
                DocumentType.Payment,
                payment.Id,
                paymentNumber,
                $"Purchase payment {paymentNumber} for {purchaseNumber}",
                [
                    new JournalDraftLine(accountsPayableId, tender.Request.AmountPaisa, 0, SupplierId: supplier.Id, Description: "Supplier payable settled"),
                    new JournalDraftLine(tender.Method.AccountId, 0, tender.Request.AmountPaisa, Description: $"{tender.Method.Name} paid")
                ])!;

            supplierRunningBalance = checked(supplierRunningBalance - tender.Request.AmountPaisa);
            _db.SupplierLedgerEntries.Add(new SupplierLedgerEntry
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                SupplierId = supplier.Id,
                EntryDateUtc = now,
                EntryType = SupplierLedgerEntryType.PaymentMade,
                DebitPaisa = tender.Request.AmountPaisa,
                CreditPaisa = 0,
                BalanceAfterPaisa = supplierRunningBalance,
                DocumentType = DocumentType.Payment,
                DocumentId = payment.Id,
                DocumentNumber = paymentNumber,
                PaymentId = payment.Id,
                JournalEntryId = paymentJournal.Id,
                Notes = $"Payment for {purchaseNumber}",
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });

            if (isCash && cashSession is not null)
            {
                _db.CashTransactions.Add(new CashTransaction
                {
                    StoreId = context.Store.Id,
                    BranchId = context.Branch.Id,
                    CashRegisterId = cashSession.CashRegisterId,
                    CashSessionId = cashSession.Id,
                    TransactionType = CashTransactionType.SupplierPayment,
                    Direction = CashFlowDirection.Out,
                    AmountPaisa = tender.Request.AmountPaisa,
                    OccurredAtUtc = now,
                    SourceDocumentType = DocumentType.Purchase,
                    SourceDocumentId = purchase.Id,
                    SourceDocumentNumber = purchaseNumber,
                    PaymentId = payment.Id,
                    Description = $"Cash purchase payment {purchaseNumber}",
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id
                });
            }
        }

        supplier.BalancePaisa = supplierRunningBalance;
        supplier.UpdatedAtUtc = now;
        supplier.UpdatedByUserId = context.Operator.Id;

        PostingSupport.AddAudit(_db, context, "purchase.post", nameof(Purchase), purchase.Id, $"{purchaseNumber}: {purchase.GrandTotalPaisa} paisa");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await GetPurchaseAsync(purchase.Id, cancellationToken);
    }

    public async Task<PurchaseReturnResultDto> CreatePurchaseReturnAsync(CreatePurchaseReturnRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Items is null || request.Items.Count == 0 || request.Items.Any(item => item.QuantityMilli <= 0)
            || request.Items.Select(item => item.PurchaseItemId).Distinct().Count() != request.Items.Count
            || request.Reason?.Length > 512 || request.Notes?.Length > 1000
            || request.RefundAmountPaisa is <= 0
            || request.NegotiatedCreditPaisa is <= 0
            || request.RefundReferenceNumber?.Trim().Length > 64)
            throw AppException.Validation("purchase_return_invalid", "Add unique purchase lines with positive quantities, a valid reason and a positive negotiated credit if supplied.");
        if (request.RefundMethodId is null && (request.RefundAmountPaisa is not null || Clean(request.RefundReferenceNumber) is not null))
            throw AppException.Validation("refund_method_required", "Select a refund method when recording a supplier refund.");
        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        if (_db.CurrentUserId is not null) await PostingPermissions.RequireAsync(_db, context.Operator, "purchases.return", cancellationToken);
        var purchase = await _db.Purchases.FirstOrDefaultAsync(item => item.Id == request.PurchaseId
            && item.StoreId == context.Store.Id && item.BranchId == context.Branch.Id, cancellationToken)
            ?? throw AppException.NotFound("Purchase was not found.");
        if (purchase.Status != PurchaseStatus.Posted)
            throw AppException.Validation("purchase_not_returnable", "Only posted purchases can be returned.");
        var supplier = await _db.Suppliers.FirstOrDefaultAsync(item => item.Id == purchase.SupplierId && item.StoreId == context.Store.Id, cancellationToken)
            ?? throw AppException.NotFound("Supplier was not found.");
        var purchaseItems = await _db.PurchaseItems.Where(item => item.PurchaseId == purchase.Id).OrderBy(item => item.LineNumber).ToListAsync(cancellationToken);
        var byId = purchaseItems.ToDictionary(item => item.Id);
        var returnHeaders = await _db.PurchaseReturns
            .Where(item => item.OriginalPurchaseId == purchase.Id && item.Status == ReturnStatus.Posted && item.ReversalOfPurchaseReturnId == null)
            .OrderBy(item => item.ReturnDateUtc).ThenBy(item => item.Id).ToListAsync(cancellationToken);
        var headerIds = returnHeaders.Select(item => item.Id).ToArray();
        var priorItems = headerIds.Length == 0 ? [] : await _db.PurchaseReturnItems.Where(item => headerIds.Contains(item.PurchaseReturnId))
            .OrderBy(item => item.LineNumber).ToListAsync(cancellationToken);
        var invoiceShares = DiscountAllocator.Allocate(purchase.InvoiceDiscountPaisa, purchaseItems.Select(item => item.NetCostPaisa).ToArray());
        var shareById = purchaseItems.Select((item, index) => new { item.Id, Share = invoiceShares[index] }).ToDictionary(item => item.Id, item => item.Share);
        var priorQuantity = new Dictionary<Guid, long>();
        var priorDiscount = new Dictionary<Guid, long>();
        var priorTax = new Dictionary<Guid, long>();
        var priorInvoiceDiscount = new Dictionary<Guid, long>();
        foreach (var prior in priorItems)
        {
            if (!byId.TryGetValue(prior.PurchaseItemId, out var original)) continue;
            var before = priorQuantity.GetValueOrDefault(original.Id);
            var after = checked(before + prior.QuantityMilli);
            priorDiscount[original.Id] = checked(priorDiscount.GetValueOrDefault(original.Id) + prior.LineDiscountPaisa);
            priorTax[original.Id] = checked(priorTax.GetValueOrDefault(original.Id) + prior.TaxPaisa);
            var remainingShare = Math.Max(0, shareById[original.Id] - priorInvoiceDiscount.GetValueOrDefault(original.Id));
            var invoiceShare = after >= original.QuantityMilli ? remainingShare : Math.Min(remainingShare,
                MoneyMath.Prorate(shareById[original.Id], prior.QuantityMilli, original.QuantityMilli));
            priorInvoiceDiscount[original.Id] = checked(priorInvoiceDiscount.GetValueOrDefault(original.Id) + invoiceShare);
            priorQuantity[original.Id] = after;
        }
        if (request.Items.Any(line => !byId.ContainsKey(line.PurchaseItemId)))
            throw AppException.Validation("purchase_return_line_invalid", "A return line does not belong to this purchase.");
        var requestedProductIds = request.Items.Select(line => byId[line.PurchaseItemId].ProductId).Distinct().ToArray();
        var products = await _db.Products.Where(item => item.StoreId == context.Store.Id && requestedProductIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var plans = new List<(PurchaseItem Original, Product Product, StockBalance Balance, ProductBatch? Batch, long Quantity, long BaseQuantity,
            long Gross, long Discount, long Net, long Tax, long InvoiceShare, long Total, long InventoryUnitCostMicro, long InventoryValue)>();
        long subtotal = 0, taxTotal = 0, grandTotal = 0, inventoryRemoved = 0;
        var reservedStock = new Dictionary<Guid, long>();
        var reservedBatchStock = new Dictionary<Guid, long>();
        foreach (var line in request.Items)
        {
            var original = byId[line.PurchaseItemId];
            if (line.QuantityMilli > original.QuantityMilli - priorQuantity.GetValueOrDefault(original.Id))
                throw AppException.Validation("purchase_return_quantity_invalid", $"Return quantity for {original.ProductNameSnapshot} exceeds the remaining received quantity.");
            var product = products.GetValueOrDefault(original.ProductId)
                ?? throw AppException.Validation("product_invalid", "A product on the purchase was not found.");
            var baseQty = QuantityMath.ToBaseQuantityMilli(line.QuantityMilli, original.ConversionNumerator, original.ConversionDenominator);
            if (baseQty <= 0) throw AppException.Validation("purchase_return_quantity_invalid", "Return quantity is too small after unit conversion.");
            var after = checked(priorQuantity.GetValueOrDefault(original.Id) + line.QuantityMilli);
            var discountRemaining = original.LineDiscountPaisa - priorDiscount.GetValueOrDefault(original.Id);
            var discount = after >= original.QuantityMilli ? discountRemaining : Math.Min(discountRemaining,
                MoneyMath.Prorate(original.LineDiscountPaisa, line.QuantityMilli, original.QuantityMilli));
            var taxRemaining = original.TaxPaisa - priorTax.GetValueOrDefault(original.Id);
            var tax = after >= original.QuantityMilli ? taxRemaining : Math.Min(taxRemaining,
                MoneyMath.Prorate(original.TaxPaisa, line.QuantityMilli, original.QuantityMilli));
            var gross = MoneyMath.LineAmount(line.QuantityMilli, original.UnitCostPaisa);
            var net = checked(gross - discount);
            var shareRemaining = shareById[original.Id] - priorInvoiceDiscount.GetValueOrDefault(original.Id);
            var invoiceShare = after >= original.QuantityMilli ? shareRemaining : Math.Min(shareRemaining,
                MoneyMath.Prorate(shareById[original.Id], line.QuantityMilli, original.QuantityMilli));
            var total = checked(net + tax - invoiceShare);
            var balance = await _db.StockBalances.FirstOrDefaultAsync(item => item.BranchId == context.Branch.Id && item.ProductId == product.Id, cancellationToken)
                ?? throw AppException.Validation("insufficient_stock", $"{product.Name} has no stock available to return.");
            var reserved = reservedStock.GetValueOrDefault(product.Id);
            if (baseQty > balance.QuantityMilli - reserved)
                throw AppException.Validation("insufficient_stock", $"{product.Name} does not have enough stock to return.");
            reservedStock[product.Id] = checked(reserved + baseQty);

            ProductBatch? batch = null;
            if (product.IsBatchTracked)
            {
                if (original.ProductBatchId is not { } batchId)
                {
                    throw AppException.Validation("batch_history_missing", $"The original purchase line for {product.Name} has no batch record.");
                }

                batch = await BatchSupport.FindAsync(_db, context.Branch.Id, product.Id, batchId, cancellationToken)
                    ?? throw AppException.Validation("batch_not_found", $"The batch for {product.Name} was not found.");
                var reservedBatch = reservedBatchStock.GetValueOrDefault(batch.Id);
                if (baseQty > batch.RemainingQuantityMilli - reservedBatch)
                {
                    throw AppException.Validation("insufficient_batch_stock", $"Batch {batch.BatchNumber} for {product.Name} does not have enough remaining stock to return.");
                }

                reservedBatchStock[batch.Id] = checked(reservedBatch + baseQty);
            }

            var costMicro = balance.AverageCostMicroPaisa;
            var inventoryValue = WeightedAverageCost.ValuePaisa(baseQty, costMicro);
            subtotal = checked(subtotal + net - invoiceShare);
            taxTotal = checked(taxTotal + tax);
            grandTotal = checked(grandTotal + total);
            inventoryRemoved = checked(inventoryRemoved + inventoryValue);
            plans.Add((original, product, balance, batch, line.QuantityMilli, baseQty, gross, discount, net, tax, invoiceShare,
                total, costMicro, inventoryValue));
            priorQuantity[original.Id] = after;
            priorDiscount[original.Id] = checked(priorDiscount.GetValueOrDefault(original.Id) + discount);
            priorTax[original.Id] = checked(priorTax.GetValueOrDefault(original.Id) + tax);
            priorInvoiceDiscount[original.Id] = checked(priorInvoiceDiscount.GetValueOrDefault(original.Id) + invoiceShare);
        }
        var calculatedReturnTotal = grandTotal;
        if (request.NegotiatedCreditPaisa is long negotiatedCredit)
        {
            if (negotiatedCredit > calculatedReturnTotal)
            {
                throw AppException.Validation(
                    "negotiated_credit_invalid",
                    $"Negotiated return credit cannot exceed the calculated return value of {calculatedReturnTotal} paisa.");
            }

            var reduction = checked(calculatedReturnTotal - negotiatedCredit);
            var subtotalReduction = Math.Min(subtotal, reduction);
            subtotal -= subtotalReduction;
            reduction -= subtotalReduction;
            var taxReduction = Math.Min(taxTotal, reduction);
            taxTotal -= taxReduction;
            grandTotal = negotiatedCredit;
        }

        var variance = checked(grandTotal - inventoryRemoved);

        PaymentMethod? refundMethod = null;
        string? refundReference = null;
        long refundReceived = 0;
        CashSession? refundCashSession = null;
        if (request.RefundMethodId is Guid refundMethodId)
        {
            refundMethod = await _db.PaymentMethods.FirstOrDefaultAsync(
                item => item.Id == refundMethodId && item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive,
                cancellationToken) ?? throw AppException.Validation("payment_method_invalid", "Select an active refund method.");
            var maxRefund = Math.Max(0, checked(grandTotal - Math.Max(0, supplier.BalancePaisa)));
            var requestedRefund = request.RefundAmountPaisa ?? maxRefund;
            if (requestedRefund <= 0 || requestedRefund > maxRefund)
            {
                throw AppException.Validation(
                    "refund_amount_invalid",
                    $"Refund amount must be greater than zero and cannot exceed the supplier refundable credit of {maxRefund} paisa.");
            }

            refundReference = Clean(request.RefundReferenceNumber);
            if (refundMethod.RequiresReference && refundReference is null)
            {
                throw AppException.Validation("reference_required", $"A reference is required for {refundMethod.Name}.");
            }

            if (refundMethod.IsCashDrawer)
            {
                refundCashSession = await PostingSupport.GetOpenCashSessionAsync(_db, context.Store.Id, context.Branch.Id, cancellationToken);
            }

            refundReceived = requestedRefund;
        }

        var credit = checked(grandTotal - refundReceived);
        var returnNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.PurchaseReturn, cancellationToken);
        var header = new PurchaseReturn
        {
            StoreId = context.Store.Id, BranchId = context.Branch.Id, DocumentNumber = returnNumber,
            OriginalPurchaseId = purchase.Id, SupplierId = supplier.Id, ProcessedByUserId = context.Operator.Id,
            ReturnDateUtc = now, Reason = Clean(request.Reason), SubtotalPaisa = subtotal, TaxTotalPaisa = taxTotal,
            GrandTotalPaisa = grandTotal, RefundReceivedPaisa = refundReceived, CreditPaisa = credit,
            InventoryValueRemovedPaisa = inventoryRemoved, PurchasePriceVariancePaisa = variance,
            Status = ReturnStatus.Posted, Notes = Clean(request.Notes), CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
        };
        _db.PurchaseReturns.Add(header);
        for (var i = 0; i < plans.Count; i++)
        {
            var plan = plans[i];
            var item = new PurchaseReturnItem
            {
                PurchaseReturnId = header.Id, LineNumber = i + 1, PurchaseItemId = plan.Original.Id,
                ProductId = plan.Product.Id, ProductUnitId = plan.Original.ProductUnitId, ProductBatchId = plan.Batch?.Id ?? plan.Original.ProductBatchId,
                ProductNameSnapshot = plan.Original.ProductNameSnapshot, UnitNameSnapshot = plan.Original.UnitNameSnapshot,
                QuantityMilli = plan.Quantity, BaseQuantityMilli = plan.BaseQuantity, UnitCostPaisa = plan.Original.UnitCostPaisa,
                GrossCostPaisa = plan.Gross, LineDiscountPaisa = plan.Discount, NetCostPaisa = plan.Net,
                TaxRateBasisPoints = plan.Original.TaxRateBasisPoints, TaxPaisa = plan.Tax, LineTotalPaisa = plan.Total,
                InventoryUnitCostMicroPaisa = plan.InventoryUnitCostMicro, InventoryValueRemovedPaisa = plan.InventoryValue
            };
            _db.PurchaseReturnItems.Add(item);
            plan.Balance.QuantityMilli -= plan.BaseQuantity;
            plan.Balance.AverageCostMicroPaisa = WeightedAverageCost.AverageAfterIssue(plan.Balance.QuantityMilli + plan.BaseQuantity,
                plan.Balance.AverageCostMicroPaisa, plan.BaseQuantity);
            plan.Balance.UpdatedAtUtc = now;
            if (plan.Batch is not null)
            {
                BatchSupport.Issue(plan.Batch, plan.BaseQuantity, now, context.Operator.Id);
            }

            _db.StockMovements.Add(new StockMovement
            {
                StoreId = context.Store.Id, BranchId = context.Branch.Id, ProductId = plan.Product.Id,
                ProductBatchId = plan.Batch?.Id,
                MovementType = StockMovementType.PurchaseReturn, QuantityInMilli = 0, QuantityOutMilli = plan.BaseQuantity,
                UnitCostMicroPaisa = plan.InventoryUnitCostMicro, TotalCostPaisa = plan.InventoryValue,
                BalanceAfterMilli = plan.Balance.QuantityMilli, SourceDocumentType = DocumentType.PurchaseReturn,
                SourceDocumentId = header.Id, SourceDocumentNumber = returnNumber, SourceLineId = item.Id,
                OccurredAtUtc = now, CreatedAtUtc = now, CreatedByUserId = context.Operator.Id
            });
        }
        var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
        var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);
        var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
        var journalLines = new List<JournalDraftLine>();
        if (grandTotal > 0) journalLines.Add(new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.AccountsPayable), grandTotal, 0,
            SupplierId: supplier.Id, Description: "Supplier return credit"));
        if (inventoryRemoved > 0) journalLines.Add(new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.Inventory), 0, inventoryRemoved, Description: "Inventory returned to supplier"));
        if (variance > 0) journalLines.Add(new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.PurchasePriceVariance), 0, variance, Description: "Purchase return price variance"));
        else if (variance < 0) journalLines.Add(new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.PurchasePriceVariance), -variance, 0, Description: "Purchase return price variance"));
        var journal = PostingSupport.AddJournal(_db, context, periodId, journalNumber, DocumentType.PurchaseReturn, header.Id, returnNumber,
            $"Purchase return {returnNumber} for {purchase.DocumentNumber}", journalLines);
        supplier.BalancePaisa = checked(supplier.BalancePaisa - grandTotal);
        supplier.UpdatedAtUtc = now;
        supplier.UpdatedByUserId = context.Operator.Id;
        _db.SupplierLedgerEntries.Add(new SupplierLedgerEntry
        {
            StoreId = context.Store.Id, BranchId = context.Branch.Id, SupplierId = supplier.Id,
            EntryDateUtc = now, EntryType = SupplierLedgerEntryType.PurchaseReturn, DebitPaisa = grandTotal, CreditPaisa = 0,
            BalanceAfterPaisa = supplier.BalancePaisa, DocumentType = DocumentType.PurchaseReturn,
            DocumentId = header.Id, DocumentNumber = returnNumber, JournalEntryId = journal?.Id,
            Notes = $"Return {returnNumber} for {purchase.DocumentNumber}", CreatedAtUtc = now, CreatedByUserId = context.Operator.Id
        });

        if (refundReceived > 0 && refundMethod is not null)
        {
            var paymentNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Payment, cancellationToken);
            var paymentJournalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
            var refundPayment = new Payment
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                DocumentNumber = paymentNumber,
                Purpose = PaymentPurpose.SupplierRefund,
                Direction = PaymentDirection.MoneyIn,
                PaymentMethodId = refundMethod.Id,
                AmountPaisa = refundReceived,
                PaidAtUtc = now,
                CashSessionId = refundMethod.IsCashDrawer ? refundCashSession?.Id : null,
                SupplierId = supplier.Id,
                PurchaseReturnId = header.Id,
                ReferenceNumber = refundReference,
                Notes = $"Supplier refund for {returnNumber}",
                Status = PaymentStatus.Posted,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id,
                RowVersion = 1
            };
            _db.Payments.Add(refundPayment);

            var refundJournal = PostingSupport.AddJournal(
                _db,
                context,
                periodId,
                paymentJournalNumber,
                DocumentType.Payment,
                refundPayment.Id,
                paymentNumber,
                $"Supplier refund {paymentNumber} for {returnNumber}",
                [
                    new JournalDraftLine(refundMethod.AccountId, refundReceived, 0, Description: $"{refundMethod.Name} refund received"),
                    new JournalDraftLine(
                        PostingSupport.RequireAccount(accounts, AccountCodes.AccountsPayable),
                        0,
                        refundReceived,
                        SupplierId: supplier.Id,
                        Description: "Supplier payable reduced by refund")
                ])!;

            supplier.BalancePaisa = checked(supplier.BalancePaisa + refundReceived);
            _db.SupplierLedgerEntries.Add(new SupplierLedgerEntry
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                SupplierId = supplier.Id,
                EntryDateUtc = now,
                EntryType = SupplierLedgerEntryType.RefundReceived,
                DebitPaisa = 0,
                CreditPaisa = refundReceived,
                BalanceAfterPaisa = supplier.BalancePaisa,
                DocumentType = DocumentType.Payment,
                DocumentId = refundPayment.Id,
                DocumentNumber = paymentNumber,
                PaymentId = refundPayment.Id,
                JournalEntryId = refundJournal.Id,
                Notes = $"Refund for return {returnNumber}",
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });

            if (refundMethod.IsCashDrawer && refundCashSession is not null)
            {
                _db.CashTransactions.Add(new CashTransaction
                {
                    StoreId = context.Store.Id,
                    BranchId = context.Branch.Id,
                    CashRegisterId = refundCashSession.CashRegisterId,
                    CashSessionId = refundCashSession.Id,
                    TransactionType = CashTransactionType.SupplierRefund,
                    Direction = CashFlowDirection.In,
                    AmountPaisa = refundReceived,
                    OccurredAtUtc = now,
                    SourceDocumentType = DocumentType.PurchaseReturn,
                    SourceDocumentId = header.Id,
                    SourceDocumentNumber = returnNumber,
                    PaymentId = refundPayment.Id,
                    Description = $"Cash supplier refund {returnNumber}",
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id
                });
            }
        }

        if (purchaseItems.All(item => priorQuantity.GetValueOrDefault(item.Id) >= item.QuantityMilli))
        {
            purchase.Status = PurchaseStatus.Reversed;
            purchase.UpdatedAtUtc = now;
            purchase.UpdatedByUserId = context.Operator.Id;
        }
        PostingSupport.AddAudit(
            _db,
            context,
            "purchase_return.post",
            nameof(PurchaseReturn),
            header.Id,
            $"{returnNumber}: {grandTotal} paisa"
            + (grandTotal == calculatedReturnTotal ? string.Empty : $" (negotiated; calculated {calculatedReturnTotal})"));
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PurchaseReturnResultDto(header.Id, returnNumber, purchase.DocumentNumber, grandTotal, credit,
            inventoryRemoved, variance, supplier.Name, now, refundReceived);
    }

    public async Task<IReadOnlyList<PurchaseReturnListItemDto>> GetPurchaseReturnsAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        return await (
            from item in _db.PurchaseReturns
            join original in _db.Purchases on item.OriginalPurchaseId equals original.Id
            join supplier in _db.Suppliers on item.SupplierId equals supplier.Id
            where item.StoreId == context.Store.Id
            orderby item.ReturnDateUtc descending, item.Id descending
            select new PurchaseReturnListItemDto(
                item.Id,
                item.DocumentNumber,
                item.OriginalPurchaseId,
                original.DocumentNumber,
                supplier.Name,
                item.ReturnDateUtc,
                item.GrandTotalPaisa,
                item.RefundReceivedPaisa,
                item.CreditPaisa,
                item.Status.ToString(),
                item.ReversalOfPurchaseReturnId != null))
            .Take(250)
            .ToListAsync(cancellationToken);
    }

    public async Task<PurchaseReturnResultDto> ReversePurchaseReturnAsync(
        Guid id,
        ReversePurchaseReturnRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reason = Clean(request.Reason);
        var notes = Clean(request.Notes);
        if (reason is { Length: > 512 } || notes is { Length: > 1000 })
        {
            throw AppException.Validation("purchase_return_invalid", "Reversal reason or notes are too long.");
        }

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "purchases.return.reverse", cancellationToken);

        var original = await _db.PurchaseReturns.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id && item.BranchId == context.Branch.Id,
            cancellationToken) ?? throw AppException.NotFound("Purchase return was not found.");
        if (original.ReversalOfPurchaseReturnId is not null)
        {
            throw AppException.Validation("reversal_not_reversible", "A reversal document cannot itself be reversed.");
        }

        if (original.Status != ReturnStatus.Posted)
        {
            throw AppException.Conflict("purchase_return_not_reversible", "Only a posted purchase return can be reversed.");
        }

        if (await _db.PurchaseReturns.AnyAsync(item => item.ReversalOfPurchaseReturnId == original.Id, cancellationToken))
        {
            throw AppException.Conflict("purchase_return_already_reversed", "This purchase return has already been reversed.");
        }

        var purchase = await _db.Purchases.FirstOrDefaultAsync(
            item => item.Id == original.OriginalPurchaseId && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.Conflict("purchase_missing", "The original purchase no longer exists.");
        var supplier = await _db.Suppliers.FirstOrDefaultAsync(
            item => item.Id == original.SupplierId && item.StoreId == context.Store.Id && !item.IsDeleted,
            cancellationToken) ?? throw AppException.Conflict("supplier_missing", "The supplier on the purchase return no longer exists.");

        var originalItems = await _db.PurchaseReturnItems
            .Where(item => item.PurchaseReturnId == original.Id)
            .OrderBy(item => item.LineNumber)
            .ToListAsync(cancellationToken);
        var originalJournal = await _db.JournalEntries.FirstOrDefaultAsync(
            item => item.StoreId == context.Store.Id
                    && item.SourceDocumentType == DocumentType.PurchaseReturn
                    && item.SourceDocumentId == original.Id
                    && item.Status == JournalEntryStatus.Posted,
            cancellationToken) ?? throw AppException.Conflict("purchase_return_journal_missing", "The original purchase return journal entry was not found.");
        var originalJournalLines = await _db.JournalLines
            .Where(line => line.JournalEntryId == originalJournal.Id)
            .OrderBy(line => line.LineNumber)
            .ToListAsync(cancellationToken);
        var originalLedger = await _db.SupplierLedgerEntries.FirstOrDefaultAsync(
            item => item.StoreId == context.Store.Id
                    && item.SupplierId == supplier.Id
                    && item.DocumentType == DocumentType.PurchaseReturn
                    && item.DocumentId == original.Id
                    && item.EntryType == SupplierLedgerEntryType.PurchaseReturn,
            cancellationToken) ?? throw AppException.Conflict("purchase_return_ledger_missing", "The original purchase return supplier ledger entry was not found.");

        var originalRefunds = await _db.Payments
            .Where(item => item.StoreId == context.Store.Id
                           && item.PurchaseReturnId == original.Id
                           && item.Purpose == PaymentPurpose.SupplierRefund
                           && item.ReversalOfPaymentId == null
                           && item.Status == PaymentStatus.Posted)
            .OrderBy(item => item.PaidAtUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        if (originalRefunds.Sum(item => item.AmountPaisa) != original.RefundReceivedPaisa)
        {
            throw AppException.Conflict("refund_payment_mismatch", "Supplier refund payments do not match the return's refund received amount.");
        }

        var refundPlans = new List<RefundReversalPlan>();
        foreach (var refundPayment in originalRefunds)
        {
            var method = await _db.PaymentMethods.FirstOrDefaultAsync(
                item => item.Id == refundPayment.PaymentMethodId && item.StoreId == context.Store.Id,
                cancellationToken) ?? throw AppException.Conflict("payment_method_missing", "A refund payment method no longer exists.");
            var refundJournal = await _db.JournalEntries.FirstOrDefaultAsync(
                item => item.StoreId == context.Store.Id
                        && item.SourceDocumentType == DocumentType.Payment
                        && item.SourceDocumentId == refundPayment.Id
                        && item.Status == JournalEntryStatus.Posted,
                cancellationToken) ?? throw AppException.Conflict("payment_journal_missing", "A supplier refund journal entry was not found.");
            var refundJournalLines = await _db.JournalLines
                .Where(line => line.JournalEntryId == refundJournal.Id)
                .OrderBy(line => line.LineNumber)
                .ToListAsync(cancellationToken);
            var refundLedger = await _db.SupplierLedgerEntries.FirstOrDefaultAsync(
                item => item.PaymentId == refundPayment.Id && item.EntryType == SupplierLedgerEntryType.RefundReceived,
                cancellationToken) ?? throw AppException.Conflict("payment_ledger_missing", "A supplier refund ledger entry was not found.");
            CashTransaction? refundCash = null;
            if (method.IsCashDrawer)
            {
                refundCash = await _db.CashTransactions.FirstOrDefaultAsync(
                    item => item.PaymentId == refundPayment.Id
                            && item.Direction == CashFlowDirection.In
                            && item.ReversalOfCashTransactionId == null,
                    cancellationToken) ?? throw AppException.Conflict("payment_cash_transaction_missing", "A supplier refund cash movement was not found.");
            }

            refundPlans.Add(new RefundReversalPlan(refundPayment, method, refundJournal, refundJournalLines, refundLedger, refundCash));
        }

        CashSession? cashSession = null;
        if (refundPlans.Any(plan => plan.Method.IsCashDrawer))
        {
            cashSession = await PostingSupport.GetOpenCashSessionAsync(_db, context.Store.Id, context.Branch.Id, cancellationToken);
            var cashRequired = checked(refundPlans.Where(plan => plan.Method.IsCashDrawer).Sum(plan => plan.OriginalPayment.AmountPaisa));
            await PostingSupport.EnsureCashAvailableAsync(_db, cashSession, cashRequired, cancellationToken);
        }

        var now = DateTimeOffset.UtcNow;
        var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
        var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);
        var returnNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.PurchaseReturn, cancellationToken);
        var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
        var reversalReason = reason ?? $"Reversal of {original.DocumentNumber}";
        if (reversalReason.Length > 512)
        {
            reversalReason = reversalReason[..512];
        }

        var reversal = new PurchaseReturn
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            DocumentNumber = returnNumber,
            OriginalPurchaseId = original.OriginalPurchaseId,
            SupplierId = supplier.Id,
            ProcessedByUserId = context.Operator.Id,
            ReturnDateUtc = now,
            Reason = reversalReason,
            SubtotalPaisa = original.SubtotalPaisa,
            TaxTotalPaisa = original.TaxTotalPaisa,
            GrandTotalPaisa = original.GrandTotalPaisa,
            RefundReceivedPaisa = original.RefundReceivedPaisa,
            CreditPaisa = original.CreditPaisa,
            InventoryValueRemovedPaisa = original.InventoryValueRemovedPaisa,
            PurchasePriceVariancePaisa = original.PurchasePriceVariancePaisa,
            Status = ReturnStatus.Posted,
            ReversalOfPurchaseReturnId = original.Id,
            Notes = notes,
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id,
            RowVersion = 1
        };
        _db.PurchaseReturns.Add(reversal);
        original.Status = ReturnStatus.Reversed;

        var productIds = originalItems.Select(item => item.ProductId).Distinct().ToList();
        var originalProducts = await _db.Products
            .Where(item => item.StoreId == context.Store.Id && productIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var balances = await _db.StockBalances
            .Where(balance => balance.BranchId == context.Branch.Id && productIds.Contains(balance.ProductId))
            .ToDictionaryAsync(balance => balance.ProductId, cancellationToken);
        foreach (var originalItem in originalItems)
        {
            ProductBatch? batch = null;
            if (originalItem.ProductBatchId is { } originalBatchId)
            {
                batch = await BatchSupport.FindAsync(_db, context.Branch.Id, originalItem.ProductId, originalBatchId, cancellationToken)
                    ?? throw AppException.Conflict("batch_not_found", "The original purchase-return batch was not found.");
            }
            else if (originalProducts.TryGetValue(originalItem.ProductId, out var originalProduct) && originalProduct.IsBatchTracked)
            {
                throw AppException.Conflict("batch_history_missing", "The original purchase-return line has no batch record.");
            }

            if (!balances.TryGetValue(originalItem.ProductId, out var balance))
            {
                balance = new StockBalance
                {
                    BranchId = context.Branch.Id,
                    ProductId = originalItem.ProductId,
                    QuantityMilli = 0,
                    AverageCostMicroPaisa = 0,
                    UpdatedAtUtc = now,
                    RowVersion = 1
                };
                _db.StockBalances.Add(balance);
                balances[originalItem.ProductId] = balance;
            }

            if (batch is not null)
            {
                BatchSupport.Restore(batch, originalItem.BaseQuantityMilli, now, context.Operator.Id);
            }

            var newAverage = WeightedAverageCost.ApplyReceipt(
                balance.QuantityMilli,
                balance.AverageCostMicroPaisa,
                originalItem.BaseQuantityMilli,
                originalItem.InventoryValueRemovedPaisa);
            var newQuantity = checked(balance.QuantityMilli + originalItem.BaseQuantityMilli);
            balance.QuantityMilli = newQuantity;
            balance.AverageCostMicroPaisa = newAverage;
            balance.UpdatedAtUtc = now;

            var reversalItem = new PurchaseReturnItem
            {
                PurchaseReturnId = reversal.Id,
                LineNumber = originalItem.LineNumber,
                PurchaseItemId = originalItem.PurchaseItemId,
                ProductId = originalItem.ProductId,
                ProductUnitId = originalItem.ProductUnitId,
                ProductBatchId = originalItem.ProductBatchId,
                ProductNameSnapshot = originalItem.ProductNameSnapshot,
                UnitNameSnapshot = originalItem.UnitNameSnapshot,
                QuantityMilli = originalItem.QuantityMilli,
                BaseQuantityMilli = originalItem.BaseQuantityMilli,
                UnitCostPaisa = originalItem.UnitCostPaisa,
                GrossCostPaisa = originalItem.GrossCostPaisa,
                LineDiscountPaisa = originalItem.LineDiscountPaisa,
                NetCostPaisa = originalItem.NetCostPaisa,
                TaxRateBasisPoints = originalItem.TaxRateBasisPoints,
                TaxPaisa = originalItem.TaxPaisa,
                LineTotalPaisa = originalItem.LineTotalPaisa,
                InventoryUnitCostMicroPaisa = originalItem.InventoryUnitCostMicroPaisa,
                InventoryValueRemovedPaisa = originalItem.InventoryValueRemovedPaisa
            };
            _db.PurchaseReturnItems.Add(reversalItem);

            _db.StockMovements.Add(new StockMovement
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                ProductId = originalItem.ProductId,
                ProductBatchId = batch?.Id,
                MovementType = StockMovementType.PurchaseReturnReversal,
                QuantityInMilli = originalItem.BaseQuantityMilli,
                QuantityOutMilli = 0,
                UnitCostMicroPaisa = originalItem.InventoryUnitCostMicroPaisa,
                TotalCostPaisa = originalItem.InventoryValueRemovedPaisa,
                BalanceAfterMilli = newQuantity,
                SourceDocumentType = DocumentType.PurchaseReturn,
                SourceDocumentId = reversal.Id,
                SourceDocumentNumber = returnNumber,
                SourceLineId = reversalItem.Id,
                OccurredAtUtc = now,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });
        }

        originalJournal.Status = JournalEntryStatus.Reversed;
        var reversalJournal = PostingSupport.AddJournal(
            _db,
            context,
            periodId,
            journalNumber,
            DocumentType.PurchaseReturn,
            reversal.Id,
            returnNumber,
            $"Purchase return reversal {returnNumber} for {original.DocumentNumber}",
            PostingSupport.ReverseJournalLines(originalJournalLines, "Purchase return reversal"),
            originalJournal.Id) ?? throw new InvalidOperationException("A posted purchase-return reversal must create a journal entry.");

        supplier.BalancePaisa = checked(supplier.BalancePaisa + original.GrandTotalPaisa);
        _db.SupplierLedgerEntries.Add(new SupplierLedgerEntry
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            SupplierId = supplier.Id,
            EntryDateUtc = now,
            EntryType = SupplierLedgerEntryType.Reversal,
            DebitPaisa = 0,
            CreditPaisa = original.GrandTotalPaisa,
            BalanceAfterPaisa = supplier.BalancePaisa,
            DocumentType = DocumentType.PurchaseReturn,
            DocumentId = reversal.Id,
            DocumentNumber = returnNumber,
            JournalEntryId = reversalJournal!.Id,
            ReversalOfEntryId = originalLedger.Id,
            Notes = $"Reversal of return {original.DocumentNumber}",
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id
        });

        foreach (var plan in refundPlans)
        {
            var paymentNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Payment, cancellationToken);
            var paymentJournalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
            var originalPayment = plan.OriginalPayment;
            var reversalPayment = new Payment
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                DocumentNumber = paymentNumber,
                Purpose = PaymentPurpose.SupplierPayment,
                Direction = PaymentDirection.MoneyOut,
                PaymentMethodId = plan.Method.Id,
                AmountPaisa = originalPayment.AmountPaisa,
                PaidAtUtc = now,
                CashSessionId = plan.Method.IsCashDrawer ? cashSession?.Id : null,
                SupplierId = supplier.Id,
                PurchaseReturnId = reversal.Id,
                ReferenceNumber = originalPayment.ReferenceNumber,
                Notes = $"Reversal of supplier refund {originalPayment.DocumentNumber}",
                Status = PaymentStatus.Posted,
                ReversalOfPaymentId = originalPayment.Id,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id,
                RowVersion = 1
            };
            _db.Payments.Add(reversalPayment);

            originalPayment.Status = PaymentStatus.Reversed;
            plan.OriginalJournal.Status = JournalEntryStatus.Reversed;
            var paymentReversalJournal = PostingSupport.AddJournal(
                _db,
                context,
                periodId,
                paymentJournalNumber,
                DocumentType.Payment,
                reversalPayment.Id,
                paymentNumber,
                $"Supplier refund reversal {paymentNumber} for {originalPayment.DocumentNumber}",
                PostingSupport.ReverseJournalLines(plan.OriginalJournalLines, "Supplier refund reversal"),
                plan.OriginalJournal.Id) ?? throw new InvalidOperationException("A posted supplier-refund reversal must create a journal entry.");

            supplier.BalancePaisa = checked(supplier.BalancePaisa - originalPayment.AmountPaisa);
            _db.SupplierLedgerEntries.Add(new SupplierLedgerEntry
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                SupplierId = supplier.Id,
                EntryDateUtc = now,
                EntryType = SupplierLedgerEntryType.Reversal,
                DebitPaisa = originalPayment.AmountPaisa,
                CreditPaisa = 0,
                BalanceAfterPaisa = supplier.BalancePaisa,
                DocumentType = DocumentType.Payment,
                DocumentId = reversalPayment.Id,
                DocumentNumber = paymentNumber,
                PaymentId = reversalPayment.Id,
                JournalEntryId = paymentReversalJournal!.Id,
                ReversalOfEntryId = plan.OriginalLedger.Id,
                Notes = $"Reversal of supplier refund {originalPayment.DocumentNumber}",
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });

            if (plan.Method.IsCashDrawer && cashSession is not null && plan.OriginalCash is not null)
            {
                _db.CashTransactions.Add(new CashTransaction
                {
                    StoreId = context.Store.Id,
                    BranchId = context.Branch.Id,
                    CashRegisterId = cashSession.CashRegisterId,
                    CashSessionId = cashSession.Id,
                    TransactionType = CashTransactionType.SupplierPayment,
                    Direction = CashFlowDirection.Out,
                    AmountPaisa = originalPayment.AmountPaisa,
                    OccurredAtUtc = now,
                    SourceDocumentType = DocumentType.PurchaseReturn,
                    SourceDocumentId = reversal.Id,
                    SourceDocumentNumber = returnNumber,
                    PaymentId = reversalPayment.Id,
                    Description = $"Cash supplier refund reversal {paymentNumber}",
                    ReversalOfCashTransactionId = plan.OriginalCash.Id,
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id
                });
            }
        }

        supplier.UpdatedAtUtc = now;
        supplier.UpdatedByUserId = context.Operator.Id;

        var activeReturnIds = await _db.PurchaseReturns
            .Where(item => item.OriginalPurchaseId == purchase.Id
                           && item.Status == ReturnStatus.Posted
                           && item.ReversalOfPurchaseReturnId == null
                           && item.Id != original.Id)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        var allPurchaseItems = await _db.PurchaseItems
            .Where(item => item.PurchaseId == purchase.Id)
            .Select(item => new { item.Id, item.QuantityMilli })
            .ToListAsync(cancellationToken);
        var activeReturnedQuantities = activeReturnIds.Count == 0
            ? new Dictionary<Guid, long>()
            : await _db.PurchaseReturnItems
                .Where(item => activeReturnIds.Contains(item.PurchaseReturnId))
                .GroupBy(item => item.PurchaseItemId)
                .Select(group => new { Id = group.Key, Quantity = group.Sum(item => item.QuantityMilli) })
                .ToDictionaryAsync(item => item.Id, item => item.Quantity, cancellationToken);
        purchase.Status = activeReturnIds.Count > 0
                        && allPurchaseItems.All(item => activeReturnedQuantities.GetValueOrDefault(item.Id) >= item.QuantityMilli)
            ? PurchaseStatus.Reversed
            : PurchaseStatus.Posted;
        purchase.UpdatedAtUtc = now;
        purchase.UpdatedByUserId = context.Operator.Id;

        PostingSupport.AddAudit(
            _db,
            context,
            "purchase_return.reverse",
            nameof(PurchaseReturn),
            reversal.Id,
            $"{returnNumber} reverses {original.DocumentNumber}: {original.GrandTotalPaisa} paisa");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new PurchaseReturnResultDto(
            reversal.Id,
            returnNumber,
            purchase.DocumentNumber,
            reversal.GrandTotalPaisa,
            reversal.CreditPaisa,
            reversal.InventoryValueRemovedPaisa,
            reversal.PurchasePriceVariancePaisa,
            supplier.Name,
            now,
            reversal.RefundReceivedPaisa);
    }

    private async Task<List<ResolvedPurchaseLine>> ResolvePurchaseLinesAsync(
        PostingContext context,
        CreatePurchaseRequest request,
        CancellationToken cancellationToken)
    {
        var productIds = request.Items.Select(item => item.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Where(product => productIds.Contains(product.Id) && product.StoreId == context.Store.Id && !product.IsDeleted)
            .ToDictionaryAsync(product => product.Id, cancellationToken);
        var productUnits = await _db.ProductUnits
            .Where(unit => productIds.Contains(unit.ProductId))
            .ToListAsync(cancellationToken);
        var productUnitsById = productUnits.ToDictionary(unit => unit.Id);
        var units = await _db.Units.ToDictionaryAsync(unit => unit.Id, cancellationToken);

        var resolved = new List<ResolvedPurchaseLine>(request.Items.Count);
        foreach (var line in request.Items)
        {
            if (!products.TryGetValue(line.ProductId, out var product))
            {
                throw AppException.Validation("product_invalid", "A product on the purchase was not found.");
            }

            if (!product.IsActive)
            {
                throw AppException.Validation("product_inactive", $"{product.Name} is inactive and cannot be purchased.");
            }

            if (!product.IsStockTracked)
            {
                throw AppException.Validation("product_not_stock_tracked", $"{product.Name} is not stock-tracked and cannot be purchased into inventory.");
            }

            var batchNumber = Clean(line.BatchNumber);
            if (product.IsBatchTracked)
            {
                if (batchNumber is null || batchNumber.Length > 64)
                {
                    throw AppException.Validation("batch_number_required", $"A batch number (up to 64 characters) is required for {product.Name}.");
                }

                if (product.IsExpiryTracked && line.ExpiryDate is null)
                {
                    throw AppException.Validation("expiry_date_required", $"An expiry date is required for {product.Name}.");
                }

                if (line.ManufacturingDate is not null && line.ExpiryDate is not null && line.ExpiryDate < line.ManufacturingDate)
                {
                    throw AppException.Validation("expiry_date_invalid", "Expiry date cannot be before the manufacturing date.");
                }
            }

            ProductUnit? productUnit;
            if (line.ProductUnitId is { } unitId)
            {
                productUnitsById.TryGetValue(unitId, out productUnit);
                if (productUnit is null || productUnit.ProductId != product.Id || !productUnit.IsActive)
                {
                    throw AppException.Validation("product_unit_invalid", $"The selected unit is not valid for {product.Name}.");
                }
            }
            else
            {
                productUnit = productUnits
                    .Where(unit => unit.ProductId == product.Id && unit.IsActive)
                    .OrderByDescending(unit => unit.IsDefaultPurchaseUnit)
                    .ThenByDescending(unit => unit.IsBaseUnit)
                    .FirstOrDefault()
                    ?? throw AppException.Validation("product_unit_invalid", $"No active purchase unit exists for {product.Name}.");
            }

            if (!units.TryGetValue(productUnit.UnitId, out var unit))
            {
                throw AppException.Validation("product_unit_invalid", $"Unit metadata is missing for {product.Name}.");
            }

            if (line.QuantityMilli <= 0)
            {
                throw AppException.Validation("quantity_invalid", "Every purchase line must have a positive quantity.");
            }

            if (line.UnitCostPaisa < 0)
            {
                throw AppException.Validation("price_invalid", "Purchase cost cannot be negative.");
            }

            var baseQuantity = QuantityMath.ToBaseQuantityMilli(
                line.QuantityMilli,
                productUnit.ConversionNumerator,
                productUnit.ConversionDenominator);
            if (baseQuantity <= 0)
            {
                throw AppException.Validation("quantity_invalid", "The quantity is too small after unit conversion.");
            }

            resolved.Add(new ResolvedPurchaseLine(product, productUnit, unit, line.QuantityMilli, baseQuantity, line.UnitCostPaisa, line.LineDiscountPaisa,
                batchNumber, line.ManufacturingDate, line.ExpiryDate));
        }

        return resolved;
    }

    private static long ComputeBaseUnitCostMicro(long carryingCostPaisa, long baseQuantityMilli)
    {
        var numerator = (Int128)carryingCostPaisa * WeightedAverageCost.ValueDivisor;
        var rounded = (numerator + (baseQuantityMilli / 2)) / baseQuantityMilli;
        if (rounded > long.MaxValue)
        {
            throw AppException.Validation("amount_too_large", "The calculated cost is too large.");
        }

        return (long)rounded;
    }

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private sealed record ResolvedPurchaseLine(
        Product Product,
        ProductUnit ProductUnit,
        Unit Unit,
        long QuantityMilli,
        long BaseQuantityMilli,
        long UnitCostPaisa,
        long LineDiscountPaisa,
        string? BatchNumber,
        DateOnly? ManufacturingDate,
        DateOnly? ExpiryDate);

    private sealed record ResolvedTender(
        TenderRequest Request,
        PaymentMethod Method,
        string? ReferenceNumber);

    private sealed record PurchaseCostPlan(
        long BaseUnitCostMicroPaisa,
        long AverageAfterMicroPaisa,
        long BalanceAfterMilli);

    private sealed record RefundReversalPlan(
        Payment OriginalPayment,
        PaymentMethod Method,
        JournalEntry OriginalJournal,
        List<JournalLine> OriginalJournalLines,
        SupplierLedgerEntry OriginalLedger,
        CashTransaction? OriginalCash);
}
