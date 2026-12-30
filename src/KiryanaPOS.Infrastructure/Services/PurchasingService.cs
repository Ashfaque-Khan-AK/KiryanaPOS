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
                item.BaseUnitCostMicroPaisa)).ToList(),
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
            var item = new PurchaseItem
            {
                PurchaseId = purchase.Id,
                LineNumber = index + 1,
                ProductId = line.Product.Id,
                ProductUnitId = line.ProductUnit.Id,
                ProductBatchId = null,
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

            if (product.IsBatchTracked)
            {
                throw AppException.Validation("batch_tracking_not_supported", "Batch-tracked purchases are not enabled in this release.");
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

            resolved.Add(new ResolvedPurchaseLine(product, productUnit, unit, line.QuantityMilli, baseQuantity, line.UnitCostPaisa, line.LineDiscountPaisa));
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
        long LineDiscountPaisa);

    private sealed record ResolvedTender(
        TenderRequest Request,
        PaymentMethod Method,
        string? ReferenceNumber);

    private sealed record PurchaseCostPlan(
        long BaseUnitCostMicroPaisa,
        long AverageAfterMicroPaisa,
        long BalanceAfterMilli);
}
