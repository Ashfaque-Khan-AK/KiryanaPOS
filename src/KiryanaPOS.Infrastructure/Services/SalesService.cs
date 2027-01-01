using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Application.Sales;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Inventory;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Domain.Sales;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

public sealed class SalesService : ISalesService
{
    private readonly KiryanaDbContext _db;
    private readonly INumberSequenceAllocator _allocator;

    public SalesService(KiryanaDbContext db, INumberSequenceAllocator allocator)
    {
        _db = db;
        _allocator = allocator;
    }

    public async Task<IReadOnlyList<SaleListItemDto>> GetSalesAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var query = _db.Sales.Where(sale => sale.StoreId == context.Store.Id);
        if (_db.CurrentUserId is not null && !await PostingPermissions.HasAsync(_db, context.Operator, "sales.view.all", cancellationToken))
            query = query.Where(sale => sale.SoldByUserId == context.Operator.Id);
        return await query
            .OrderByDescending(sale => sale.SaleDateUtc)
            .ThenByDescending(sale => sale.Id)
            .Take(250)
            .Select(sale => new SaleListItemDto(
                sale.Id,
                sale.DocumentNumber,
                sale.SaleDateUtc,
                _db.Customers.Where(customer => customer.Id == sale.CustomerId).Select(customer => customer.Name).FirstOrDefault(),
                sale.GrandTotalPaisa,
                sale.PaidTotalPaisa,
                sale.CreditPaisa,
                sale.Status.ToString(),
                _db.SaleItems.Count(item => item.SaleId == sale.Id)))
            .ToListAsync(cancellationToken);
    }

    public async Task<SaleDetailDto> GetSaleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var sale = await _db.Sales.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.NotFound("Sale was not found.");
        if (_db.CurrentUserId is not null && sale.SoldByUserId != context.Operator.Id
            && !await PostingPermissions.HasAsync(_db, context.Operator, "sales.view.all", cancellationToken))
            throw AppException.NotFound("Sale was not found.");

        var customer = sale.CustomerId is { } customerId
            ? await _db.Customers.FirstOrDefaultAsync(item => item.Id == customerId, cancellationToken)
            : null;
        var soldBy = await _db.Users.FirstOrDefaultAsync(item => item.Id == sale.SoldByUserId, cancellationToken);
        var items = await _db.SaleItems
            .Where(item => item.SaleId == sale.Id)
            .OrderBy(item => item.LineNumber)
            .ToListAsync(cancellationToken);

        var returnIds = await _db.SaleReturns
            .Where(item => item.OriginalSaleId == sale.Id && item.Status == ReturnStatus.Posted)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);

        var returnedQuantities = returnIds.Count == 0
            ? new Dictionary<Guid, long>()
            : await _db.SaleReturnItems
                .Where(item => returnIds.Contains(item.SaleReturnId))
                .GroupBy(item => item.SaleItemId)
                .Select(group => new { SaleItemId = group.Key, Quantity = group.Sum(item => item.QuantityMilli) })
                .ToDictionaryAsync(item => item.SaleItemId, item => item.Quantity, cancellationToken);

        var payments = await _db.Payments
            .Where(item => item.SaleId == sale.Id)
            .OrderBy(item => item.PaidAtUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var methodIds = payments.Select(item => item.PaymentMethodId).Distinct().ToList();
        var methodKinds = await _db.PaymentMethods
            .Where(item => methodIds.Contains(item.Id))
            .Select(item => new { item.Id, item.Name, item.IsCashDrawer })
            .ToDictionaryAsync(item => item.Id, cancellationToken);

        var itemBatchIds = items.Where(item => item.ProductBatchId is not null).Select(item => item.ProductBatchId!.Value).Distinct().ToList();
        var itemBatchNumbers = itemBatchIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _db.ProductBatches
                .Where(item => itemBatchIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.BatchNumber, cancellationToken);
        var itemDtos = items.Select(item =>
        {
            var returned = returnedQuantities.GetValueOrDefault(item.Id);
            var returnable = Math.Max(0, item.QuantityMilli - returned);
            return new SaleDetailItemDto(
                item.Id,
                item.LineNumber,
                item.ProductId,
                item.ProductNameSnapshot,
                item.UnitNameSnapshot,
                item.QuantityMilli,
                item.UnitPricePaisa,
                item.LineDiscountPaisa,
                item.NetAmountPaisa,
                item.TaxPaisa,
                item.LineTotalPaisa,
                returned,
                returnable,
                item.UnitCostMicroPaisa,
                item.CostOfGoodsSoldPaisa,
                item.ProductBatchId,
                item.ProductBatchId is { } batchId ? itemBatchNumbers.GetValueOrDefault(batchId) : null);
        }).ToList();

        var paymentDtos = payments
            .Select(item =>
            {
                methodKinds.TryGetValue(item.PaymentMethodId, out var method);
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
            })
            .ToList();

        return new SaleDetailDto(
            sale.Id,
            sale.DocumentNumber,
            sale.SaleDateUtc,
            sale.CustomerId,
            customer?.Name,
            customer?.Phone,
            sale.Status.ToString(),
            sale.SubtotalPaisa,
            sale.LineDiscountTotalPaisa,
            sale.InvoiceDiscountPaisa,
            sale.TaxTotalPaisa,
            sale.GrandTotalPaisa,
            sale.PaidTotalPaisa,
            sale.AdvanceAppliedPaisa,
            sale.CreditPaisa,
            sale.ChangePaisa,
            sale.CostOfGoodsSoldPaisa,
            sale.Notes,
            soldBy?.FullName ?? string.Empty,
            itemDtos,
            paymentDtos,
            sale.DeviceRegistrationId);
    }

    public async Task<SaleDetailDto> CreateSaleAsync(CreateSaleRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Items is null || request.Items.Count == 0)
        {
            throw AppException.Validation("empty_cart", "A sale must contain at least one line.");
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
        HeldSale? resumedHold = null;
        if (_db.CurrentUserId is not null)
        {
            if (request.HeldSaleId is not null)
                await PostingPermissions.RequireAsync(_db, context.Operator, "sales.hold", cancellationToken);
            else
            {
                if (request.Items.Any(item => item.LineDiscountPaisa > 0))
                    await PostingPermissions.RequireAsync(_db, context.Operator, "sales.discount.item", cancellationToken);
                if (request.InvoiceDiscountPaisa > 0)
                    await PostingPermissions.RequireAsync(_db, context.Operator, "sales.discount.bill", cancellationToken);
                if (request.Items.Any(item => item.UnitPricePaisa is not null))
                    await PostingPermissions.RequireAsync(_db, context.Operator, "sales.price.override", cancellationToken);
            }
        }
        if (request.HeldSaleId is { } heldId)
        {
            resumedHold = await _db.HeldSales.FirstOrDefaultAsync(item => item.Id == heldId
                && item.StoreId == context.Store.Id && item.BranchId == context.Branch.Id, cancellationToken)
                ?? throw AppException.NotFound("Held bill was not found.");
            if (resumedHold.Status != HeldSaleStatus.Resumed || resumedHold.ExpiresAtUtc <= DateTimeOffset.UtcNow
                || (_db.CurrentUserId is not null && resumedHold.HeldByUserId != context.Operator.Id
                    && !await PostingPermissions.HasAsync(_db, context.Operator, "sales.view.all", cancellationToken)))
                throw AppException.Validation("held_sale_invalid", "Resume an active held bill before completing it.");

            var heldItems = await _db.HeldSaleItems.Where(item => item.HeldSaleId == resumedHold.Id)
                .OrderBy(item => item.LineNumber).ToListAsync(cancellationToken);
            if (heldItems.Count == 0)
                throw AppException.Validation("held_sale_invalid", "The held bill has no sale lines.");
            var lineDiscountTotal = heldItems.Sum(item => item.DiscountPaisa);
            request = request with
            {
                CustomerId = resumedHold.CustomerId,
                Items = heldItems.Select(item => new SaleLineRequest(item.ProductId, item.ProductUnitId,
                    item.QuantityMilli, item.UnitPricePaisa, item.DiscountPaisa)).ToArray(),
                InvoiceDiscountPaisa = Math.Max(0, resumedHold.DiscountPaisa - lineDiscountTotal),
                Notes = request.Notes ?? resumedHold.Notes
            };
        }

        var deviceId = await PostingSupport.ResolveDeviceRegistrationIdAsync(
            _db,
            context,
            request.DeviceRegistrationId ?? resumedHold?.DeviceRegistrationId,
            cancellationToken);
        if (deviceId is not null)
        {
            _db.CurrentDeviceRegistrationId = deviceId;
        }

        var saleDate = PostingSupport.ResolveEntryTimestamp(request.SaleDateUtc, now);
        var saleBusinessDate = BusinessTime.ToBusinessDate(saleDate, context.Store.TimeZoneId);
        var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, saleBusinessDate, cancellationToken);

        Customer? customer = null;
        if (request.CustomerId is { } customerId)
        {
            customer = await _db.Customers.FirstOrDefaultAsync(
                item => item.Id == customerId && item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive,
                cancellationToken) ?? throw AppException.Validation("customer_invalid", "Select an active customer.");
        }

        var resolvedLines = await ResolveSaleLinesAsync(context, request, saleDate, cancellationToken);
        await EnforceMinimumPriceAsync(context, resolvedLines, cancellationToken);
        var calculation = SaleCalculator.Calculate(
            resolvedLines.Select(line => new SaleCalculationLine(
                line.QuantityMilli,
                line.UnitPricePaisa,
                line.LineDiscountPaisa,
                line.Product.TaxRateBasisPoints)).ToList(),
            request.InvoiceDiscountPaisa);
        await EnforceDiscountLimitAsync(context.Operator, calculation, cancellationToken);

        var paidTotal = checked(tenders.Sum(tender => tender.AmountPaisa));
        if (paidTotal > calculation.GrandTotalPaisa)
        {
            throw AppException.Validation("payment_exceeds_total", "Payments cannot exceed the invoice total. Record cash overpayment as tendered cash for change.");
        }

        var methodIds = tenders.Select(tender => tender.PaymentMethodId).Distinct().ToList();
        var methods = await _db.PaymentMethods
            .Where(method => methodIds.Contains(method.Id) && method.StoreId == context.Store.Id && !method.IsDeleted && method.IsActive)
            .ToDictionaryAsync(method => method.Id, cancellationToken);
        var resolvedTenders = new List<ResolvedTender>(tenders.Count);
        long changeTotal = 0;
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

            long change = 0;
            if (method.IsCashDrawer)
            {
                var tendered = tender.TenderedAmountPaisa ?? tender.AmountPaisa;
                if (tendered < tender.AmountPaisa)
                {
                    throw AppException.Validation("tender_insufficient", "Cash tendered cannot be less than the applied cash amount.");
                }

                change = checked(tendered - tender.AmountPaisa);
            }
            else if (tender.TenderedAmountPaisa is { } nonCashTendered && nonCashTendered != tender.AmountPaisa)
            {
                throw AppException.Validation("non_cash_tender_invalid", "Non-cash tenders cannot overpay or carry a tendered amount different from the applied amount.");
            }

            changeTotal = checked(changeTotal + change);
            resolvedTenders.Add(new ResolvedTender(tender, method, reference, change));
        }

        var usesCashDrawer = resolvedTenders.Any(tender => tender.Method.IsCashDrawer);
        CashSession? cashSession = usesCashDrawer
            ? await PostingSupport.GetOpenCashSessionAsync(_db, context.Store.Id, context.Branch.Id, cancellationToken)
            : null;

        var due = checked(calculation.GrandTotalPaisa - paidTotal);
        var availableAdvance = customer is null ? 0 : Math.Max(0, -customer.BalancePaisa);
        var advanceApplied = Math.Min(availableAdvance, due);
        var credit = checked(due - advanceApplied);
        if (credit > 0 && _db.CurrentUserId is not null)
            await PostingPermissions.RequireAsync(_db, context.Operator, "customers.credit.create", cancellationToken);
        if (credit > 0)
        {
            if (customer is null)
            {
                throw AppException.Validation("credit_requires_customer", "Select a customer to record a credit (Udhar) sale.");
            }

            var projectedBalance = checked(customer.BalancePaisa + calculation.GrandTotalPaisa - paidTotal);
            if (projectedBalance > customer.CreditLimitPaisa)
            {
                throw AppException.Validation("credit_limit_exceeded", $"Credit limit exceeded for {customer.Name}. Increase the limit or reduce the unpaid amount.");
            }
        }

        // Simulate inventory issues in line order so cumulative stock checks and COGS are exact.
        var trackedProductIds = resolvedLines.Where(line => line.Product.IsStockTracked).Select(line => line.Product.Id).Distinct().ToList();
        var balances = await _db.StockBalances
            .Where(balance => balance.BranchId == context.Branch.Id && trackedProductIds.Contains(balance.ProductId))
            .ToDictionaryAsync(balance => balance.ProductId, cancellationToken);
        var runningQty = trackedProductIds.ToDictionary(
            id => id,
            id => balances.TryGetValue(id, out var balance) ? balance.QuantityMilli : 0);
        var runningAvg = trackedProductIds.ToDictionary(
            id => id,
            id => balances.TryGetValue(id, out var balance) ? balance.AverageCostMicroPaisa : 0);
        var batchCandidates = new Dictionary<Guid, List<ProductBatch>>();
        foreach (var productId in trackedProductIds)
        {
            batchCandidates[productId] = await BatchSupport.LoadIssueCandidatesAsync(
                _db, context.Branch.Id, productId, context.BusinessDate, cancellationToken);
        }

        var issuePlans = new List<IssuePlan>(resolvedLines.Count);
        var lowStockCandidates = new List<(Product Product, long QuantityMilli, long ReorderLevelMilli)>();
        long cogsTotal = 0;
        foreach (var line in resolvedLines)
        {
            if (!line.Product.IsStockTracked)
            {
                issuePlans.Add(new IssuePlan(0, 0, 0, 0, 0, []));
                continue;
            }

            var currentQty = runningQty[line.Product.Id];
            if (currentQty < line.BaseQuantityMilli)
            {
                throw AppException.Validation("insufficient_stock", $"Insufficient stock for {line.Product.Name}. Available: {currentQty} milli-units, required: {line.BaseQuantityMilli}.");
            }

            var currentAvg = runningAvg[line.Product.Id];
            var cogs = WeightedAverageCost.ValuePaisa(line.BaseQuantityMilli, currentAvg);
            var afterQty = checked(currentQty - line.BaseQuantityMilli);
            var afterAvg = WeightedAverageCost.AverageAfterIssue(currentQty, currentAvg, line.BaseQuantityMilli);
            IReadOnlyList<BatchAllocation> allocations = [];
            if (line.Product.IsBatchTracked)
            {
                var allocated = BatchSupport.Allocate(batchCandidates[line.Product.Id], line.BaseQuantityMilli, line.Product.Name);
                foreach (var allocation in allocated)
                {
                    BatchSupport.Issue(allocation.Batch, allocation.QuantityMilli, now, context.Operator.Id);
                }

                allocations = allocated;
            }

            runningQty[line.Product.Id] = afterQty;
            runningAvg[line.Product.Id] = afterAvg;
            cogsTotal = checked(cogsTotal + cogs);
            issuePlans.Add(new IssuePlan(currentQty, currentAvg, cogs, afterQty, afterAvg, allocations));
        }

        var hasSaleJournal = calculation.GrandTotalPaisa > 0 || cogsTotal > 0;
        var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);
        var saleNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Sale, cancellationToken);
        var saleJournalNumber = hasSaleJournal
            ? await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken)
            : null;

        var tenderNumbers = new List<(string PaymentNumber, string JournalNumber)>(resolvedTenders.Count);
        foreach (var _ in resolvedTenders)
        {
            var paymentNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Payment, cancellationToken);
            var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
            tenderNumbers.Add((paymentNumber, journalNumber));
        }

        var sale = new Sale
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            DocumentNumber = saleNumber,
            CustomerId = customer?.Id,
            CashSessionId = cashSession?.Id,
            DeviceRegistrationId = deviceId,
            SoldByUserId = context.Operator.Id,
            SaleDateUtc = saleDate,
            Status = SaleStatus.Posted,
            SubtotalPaisa = calculation.SubtotalPaisa,
            LineDiscountTotalPaisa = calculation.LineDiscountTotalPaisa,
            InvoiceDiscountPaisa = calculation.InvoiceDiscountPaisa,
            TaxTotalPaisa = calculation.TaxTotalPaisa,
            GrandTotalPaisa = calculation.GrandTotalPaisa,
            PaidTotalPaisa = paidTotal,
            AdvanceAppliedPaisa = advanceApplied,
            CreditPaisa = credit,
            ChangePaisa = changeTotal,
            CostOfGoodsSoldPaisa = cogsTotal,
            Notes = Clean(request.Notes),
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id,
            RowVersion = 1
        };
        _db.Sales.Add(sale);

        for (var index = 0; index < resolvedLines.Count; index++)
        {
            var line = resolvedLines[index];
            var calc = calculation.Lines[index];
            var plan = issuePlans[index];

            var item = new SaleItem
            {
                SaleId = sale.Id,
                LineNumber = index + 1,
                ProductId = line.Product.Id,
                ProductUnitId = line.ProductUnit.Id,
                ProductBatchId = plan.BatchAllocations.Count == 1 ? plan.BatchAllocations[0].Batch.Id : null,
                ProductNameSnapshot = line.Product.Name,
                UnitNameSnapshot = line.Unit.Name,
                BarcodeSnapshot = null,
                ConversionNumerator = line.ProductUnit.ConversionNumerator,
                ConversionDenominator = line.ProductUnit.ConversionDenominator,
                QuantityMilli = line.QuantityMilli,
                BaseQuantityMilli = line.BaseQuantityMilli,
                UnitPricePaisa = line.UnitPricePaisa,
                GrossAmountPaisa = calc.GrossAmountPaisa,
                LineDiscountPaisa = calc.LineDiscountPaisa,
                NetAmountPaisa = calc.NetAmountPaisa,
                InvoiceDiscountSharePaisa = calc.InvoiceDiscountSharePaisa,
                NetRevenuePaisa = calc.NetRevenuePaisa,
                TaxRateBasisPoints = line.Product.TaxRateBasisPoints,
                TaxPaisa = calc.TaxPaisa,
                LineTotalPaisa = calc.LineTotalPaisa,
                UnitCostMicroPaisa = plan.UnitCostMicroPaisa,
                CostOfGoodsSoldPaisa = plan.CogsPaisa
            };
            _db.SaleItems.Add(item);

            if (line.Product.IsStockTracked)
            {
                var balance = balances[line.Product.Id];
                if (plan.BatchAllocations.Count == 0)
                {
                    _db.StockMovements.Add(new StockMovement
                    {
                        StoreId = context.Store.Id,
                        BranchId = context.Branch.Id,
                        ProductId = line.Product.Id,
                        MovementType = StockMovementType.Sale,
                        QuantityInMilli = 0,
                        QuantityOutMilli = line.BaseQuantityMilli,
                        UnitCostMicroPaisa = plan.UnitCostMicroPaisa,
                        TotalCostPaisa = plan.CogsPaisa,
                        BalanceAfterMilli = plan.BalanceAfterMilli,
                        SourceDocumentType = DocumentType.Sale,
                        SourceDocumentId = sale.Id,
                        SourceDocumentNumber = saleNumber,
                        SourceLineId = item.Id,
                        OccurredAtUtc = saleDate,
                        CreatedAtUtc = now,
                        CreatedByUserId = context.Operator.Id
                    });
                }
                else
                {
                    var balanceCursor = plan.BalanceBeforeMilli;
                    var remainingCost = plan.CogsPaisa;
                    for (var allocationIndex = 0; allocationIndex < plan.BatchAllocations.Count; allocationIndex++)
                    {
                        var allocation = plan.BatchAllocations[allocationIndex];
                        var isLast = allocationIndex == plan.BatchAllocations.Count - 1;
                        var movementCost = isLast
                            ? remainingCost
                            : Math.Min(remainingCost, WeightedAverageCost.ValuePaisa(allocation.QuantityMilli, plan.UnitCostMicroPaisa));
                        remainingCost -= movementCost;
                        balanceCursor -= allocation.QuantityMilli;
                        _db.StockMovements.Add(new StockMovement
                        {
                            StoreId = context.Store.Id,
                            BranchId = context.Branch.Id,
                            ProductId = line.Product.Id,
                            ProductBatchId = allocation.Batch.Id,
                            MovementType = StockMovementType.Sale,
                            QuantityInMilli = 0,
                            QuantityOutMilli = allocation.QuantityMilli,
                            UnitCostMicroPaisa = plan.UnitCostMicroPaisa,
                            TotalCostPaisa = movementCost,
                            BalanceAfterMilli = balanceCursor,
                            SourceDocumentType = DocumentType.Sale,
                            SourceDocumentId = sale.Id,
                            SourceDocumentNumber = saleNumber,
                            SourceLineId = item.Id,
                            OccurredAtUtc = saleDate.AddTicks(allocationIndex),
                            CreatedAtUtc = now.AddTicks(allocationIndex),
                            CreatedByUserId = context.Operator.Id
                        });
                    }
                }

                balance.QuantityMilli = plan.BalanceAfterMilli;
                balance.AverageCostMicroPaisa = plan.AverageAfterMicroPaisa;
                balance.UpdatedAtUtc = now;
                lowStockCandidates.Add((line.Product, balance.QuantityMilli, balance.ReorderLevelMilli));
            }
        }

        await NotificationSupport.CreateLowStockAlertsAsync(
            _db,
            context,
            lowStockCandidates,
            now,
            cancellationToken);

        JournalEntry? saleJournal = null;
        if (saleJournalNumber is not null)
        {
            var journalLines = new List<JournalDraftLine>();
            if (sale.GrandTotalPaisa > 0)
            {
                journalLines.Add(new JournalDraftLine(
                    PostingSupport.RequireAccount(accounts, AccountCodes.AccountsReceivable),
                    sale.GrandTotalPaisa,
                    0,
                    CustomerId: customer?.Id,
                    Description: "Sale receivable"));
            }

            if (calculation.NetRevenuePaisa > 0)
            {
                journalLines.Add(new JournalDraftLine(
                    PostingSupport.RequireAccount(accounts, AccountCodes.SalesRevenue),
                    0,
                    calculation.NetRevenuePaisa,
                    Description: "Sales revenue"));
            }

            if (calculation.TaxTotalPaisa > 0)
            {
                journalLines.Add(new JournalDraftLine(
                    PostingSupport.RequireAccount(accounts, AccountCodes.TaxPayable),
                    0,
                    calculation.TaxTotalPaisa,
                    Description: "Sales tax"));
            }

            if (cogsTotal > 0)
            {
                journalLines.Add(new JournalDraftLine(
                    PostingSupport.RequireAccount(accounts, AccountCodes.CostOfGoodsSold),
                    cogsTotal,
                    0,
                    Description: "Cost of goods sold"));
                journalLines.Add(new JournalDraftLine(
                    PostingSupport.RequireAccount(accounts, AccountCodes.Inventory),
                    0,
                    cogsTotal,
                    Description: "Inventory issued"));
            }

            saleJournal = PostingSupport.AddJournal(
                _db,
                context,
                periodId,
                saleJournalNumber,
                DocumentType.Sale,
                sale.Id,
                saleNumber,
                $"Sale {saleNumber}",
                journalLines,
                postingDate: saleBusinessDate);
        }

        long customerRunningBalance = customer?.BalancePaisa ?? 0;
        if (customer is not null && sale.GrandTotalPaisa > 0)
        {
            customerRunningBalance = checked(customerRunningBalance + sale.GrandTotalPaisa);
            _db.CustomerLedgerEntries.Add(new CustomerLedgerEntry
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                CustomerId = customer.Id,
                EntryDateUtc = saleDate,
                EntryType = CustomerLedgerEntryType.CreditSale,
                DebitPaisa = sale.GrandTotalPaisa,
                CreditPaisa = 0,
                BalanceAfterPaisa = customerRunningBalance,
                DocumentType = DocumentType.Sale,
                DocumentId = sale.Id,
                DocumentNumber = saleNumber,
                JournalEntryId = saleJournal?.Id,
                Notes = $"Sale {saleNumber}",
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });
        }

        var accountsReceivableId = PostingSupport.RequireAccount(accounts, AccountCodes.AccountsReceivable);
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
                Purpose = PaymentPurpose.SaleReceipt,
                Direction = PaymentDirection.MoneyIn,
                PaymentMethodId = tender.Method.Id,
                AmountPaisa = tender.Request.AmountPaisa,
                TenderedAmountPaisa = isCash ? tender.Request.TenderedAmountPaisa ?? tender.Request.AmountPaisa : null,
                PaidAtUtc = saleDate,
                CashSessionId = isCash ? cashSession?.Id : null,
                CustomerId = customer?.Id,
                SaleId = sale.Id,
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
                $"Sale receipt {paymentNumber} for {saleNumber}",
                [
                    new JournalDraftLine(tender.Method.AccountId, tender.Request.AmountPaisa, 0, Description: $"{tender.Method.Name} received"),
                    new JournalDraftLine(accountsReceivableId, 0, tender.Request.AmountPaisa, CustomerId: customer?.Id, Description: "Sale receivable cleared")
                ],
                postingDate: saleBusinessDate)!;

            if (customer is not null)
            {
                customerRunningBalance = checked(customerRunningBalance - tender.Request.AmountPaisa);
                _db.CustomerLedgerEntries.Add(new CustomerLedgerEntry
                {
                    StoreId = context.Store.Id,
                    BranchId = context.Branch.Id,
                    CustomerId = customer.Id,
                    EntryDateUtc = saleDate,
                    EntryType = CustomerLedgerEntryType.PaymentReceived,
                    DebitPaisa = 0,
                    CreditPaisa = tender.Request.AmountPaisa,
                    BalanceAfterPaisa = customerRunningBalance,
                    DocumentType = DocumentType.Payment,
                    DocumentId = payment.Id,
                    DocumentNumber = paymentNumber,
                    PaymentId = payment.Id,
                    JournalEntryId = paymentJournal.Id,
                    Notes = $"Receipt for {saleNumber}",
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id
                });
            }

            if (isCash && cashSession is not null)
            {
                _db.CashTransactions.Add(new CashTransaction
                {
                    StoreId = context.Store.Id,
                    BranchId = context.Branch.Id,
                    CashRegisterId = cashSession.CashRegisterId,
                    CashSessionId = cashSession.Id,
                    TransactionType = CashTransactionType.SaleReceipt,
                    Direction = CashFlowDirection.In,
                    AmountPaisa = tender.Request.AmountPaisa,
                    OccurredAtUtc = saleDate,
                    SourceDocumentType = DocumentType.Sale,
                    SourceDocumentId = sale.Id,
                    SourceDocumentNumber = saleNumber,
                    PaymentId = payment.Id,
                    Description = $"Cash sale {saleNumber}",
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id
                });
            }
        }

        if (customer is not null)
        {
            customer.BalancePaisa = customerRunningBalance;
            customer.UpdatedAtUtc = now;
            customer.UpdatedByUserId = context.Operator.Id;
        }

        if (resumedHold is not null)
        {
            resumedHold.Status = HeldSaleStatus.Completed;
            resumedHold.UpdatedAtUtc = now;
            resumedHold.UpdatedByUserId = context.Operator.Id;
        }

        PostingSupport.AddAudit(_db, context, "sale.post", nameof(Sale), sale.Id, $"{saleNumber}: {sale.GrandTotalPaisa} paisa");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await GetSaleAsync(sale.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<HeldSaleListItemDto>> GetHeldSalesAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var query = _db.HeldSales.Where(item => item.StoreId == context.Store.Id && item.BranchId == context.Branch.Id
            && (item.Status == HeldSaleStatus.Held || item.Status == HeldSaleStatus.Resumed));
        if (_db.CurrentUserId is not null && !await PostingPermissions.HasAsync(_db, context.Operator, "sales.view.all", cancellationToken))
            query = query.Where(item => item.HeldByUserId == context.Operator.Id);
        var now = DateTimeOffset.UtcNow;
        var holds = (await query.OrderByDescending(item => item.HeldAtUtc).Take(100).ToListAsync(cancellationToken))
            .Where(item => item.ExpiresAtUtc is null || item.ExpiresAtUtc > now).ToList();
        if (holds.Count == 0) return [];
        var customerIds = holds.Where(item => item.CustomerId.HasValue).Select(item => item.CustomerId!.Value).Distinct().ToArray();
        var customerNames = await _db.Customers.Where(item => customerIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        var holdIds = holds.Select(item => item.Id).ToArray();
        var counts = await _db.HeldSaleItems.Where(item => holdIds.Contains(item.HeldSaleId))
            .GroupBy(item => item.HeldSaleId).Select(group => new { Id = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.Id, item => item.Count, cancellationToken);
        return holds.Select(item => new HeldSaleListItemDto(item.Id, item.HoldNumber, item.HeldAtUtc, item.CustomerId,
            item.CustomerId is { } customerId ? customerNames.GetValueOrDefault(customerId) : null,
            item.GrandTotalPaisa, item.Status.ToString(), counts.GetValueOrDefault(item.Id), item.DeviceRegistrationId)).ToArray();
    }

    public async Task<HeldSaleDetailDto> HoldSaleAsync(CreateHeldSaleRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Items is null || request.Items.Count == 0 || request.Items.Count > 200 || request.InvoiceDiscountPaisa < 0
            || request.Notes?.Length > 1000)
            throw AppException.Validation("held_sale_invalid", "A held bill needs valid lines, discount and notes.");
        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        if (_db.CurrentUserId is not null)
        {
            await PostingPermissions.RequireAsync(_db, context.Operator, "sales.hold", cancellationToken);
            if (request.Items.Any(item => item.LineDiscountPaisa > 0))
                await PostingPermissions.RequireAsync(_db, context.Operator, "sales.discount.item", cancellationToken);
            if (request.InvoiceDiscountPaisa > 0)
                await PostingPermissions.RequireAsync(_db, context.Operator, "sales.discount.bill", cancellationToken);
            if (request.Items.Any(item => item.UnitPricePaisa is not null))
                await PostingPermissions.RequireAsync(_db, context.Operator, "sales.price.override", cancellationToken);
        }
        if (request.CustomerId is { } customerId && !await _db.Customers.AnyAsync(item => item.Id == customerId
            && item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive, cancellationToken))
            throw AppException.Validation("customer_invalid", "Select an active customer.");
        var deviceId = await PostingSupport.ResolveDeviceRegistrationIdAsync(_db, context, request.DeviceRegistrationId, cancellationToken);
        if (deviceId is not null)
        {
            _db.CurrentDeviceRegistrationId = deviceId;
        }

        var now = DateTimeOffset.UtcNow;
        var resolved = await ResolveSaleLinesAsync(context,
            new CreateSaleRequest(request.CustomerId, request.Items, request.InvoiceDiscountPaisa, [], request.Notes), now, cancellationToken);
        await EnforceMinimumPriceAsync(context, resolved, cancellationToken);
        var calculation = SaleCalculator.Calculate(resolved.Select(line => new SaleCalculationLine(line.QuantityMilli,
            line.UnitPricePaisa, line.LineDiscountPaisa, line.Product.TaxRateBasisPoints)).ToList(), request.InvoiceDiscountPaisa);
        await EnforceDiscountLimitAsync(context.Operator, calculation, cancellationToken);
        var hold = new HeldSale
        {
            StoreId = context.Store.Id, BranchId = context.Branch.Id,
            HoldNumber = $"HOLD-{now:yyMMdd-HHmmss}-{Guid.NewGuid():N}"[..25].ToUpperInvariant(),
            CustomerId = request.CustomerId, DeviceRegistrationId = deviceId,
            HeldByUserId = context.Operator.Id, HeldAtUtc = now,
            ExpiresAtUtc = now.AddDays(14), Status = HeldSaleStatus.Held,
            SubtotalPaisa = calculation.SubtotalPaisa,
            DiscountPaisa = checked(calculation.LineDiscountTotalPaisa + calculation.InvoiceDiscountPaisa),
            TaxPaisa = calculation.TaxTotalPaisa, GrandTotalPaisa = calculation.GrandTotalPaisa,
            Notes = Clean(request.Notes), CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
        };
        _db.HeldSales.Add(hold);
        for (var i = 0; i < resolved.Count; i++)
        {
            var line = resolved[i];
            var calculated = calculation.Lines[i];
            _db.HeldSaleItems.Add(new HeldSaleItem
            {
                HeldSaleId = hold.Id, LineNumber = i + 1, ProductId = line.Product.Id, ProductUnitId = line.ProductUnit.Id,
                ProductNameSnapshot = line.Product.Name, UnitNameSnapshot = line.Unit.Name,
                QuantityMilli = line.QuantityMilli, BaseQuantityMilli = line.BaseQuantityMilli,
                UnitPricePaisa = line.UnitPricePaisa, DiscountPaisa = calculated.LineDiscountPaisa,
                TaxRateBasisPoints = line.Product.TaxRateBasisPoints, TaxPaisa = calculated.TaxPaisa,
                LineTotalPaisa = calculated.LineTotalPaisa, CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
            });
        }
        PostingSupport.AddAudit(_db, context, "sale.hold", nameof(HeldSale), hold.Id, hold.HoldNumber);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetHeldSaleCoreAsync(context, hold, cancellationToken);
    }

    public async Task<HeldSaleDetailDto> ResumeHeldSaleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        if (_db.CurrentUserId is not null) await PostingPermissions.RequireAsync(_db, context.Operator, "sales.hold", cancellationToken);
        var hold = await FindHeldSaleAsync(context, id, cancellationToken);
        if (hold.Status is not (HeldSaleStatus.Held or HeldSaleStatus.Resumed)
            || hold.ExpiresAtUtc is { } expires && expires <= DateTimeOffset.UtcNow)
            throw AppException.Validation("held_sale_expired", "This held bill is no longer available.");
        if (_db.CurrentUserId is not null && hold.HeldByUserId != context.Operator.Id
            && !await PostingPermissions.HasAsync(_db, context.Operator, "sales.view.all", cancellationToken))
            throw AppException.NotFound("Held bill was not found.");
        hold.Status = HeldSaleStatus.Resumed;
        hold.UpdatedAtUtc = DateTimeOffset.UtcNow;
        hold.UpdatedByUserId = context.Operator.Id;
        PostingSupport.AddAudit(_db, context, "sale.resume", nameof(HeldSale), hold.Id, hold.HoldNumber);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetHeldSaleCoreAsync(context, hold, cancellationToken);
    }

    public async Task VoidHeldSaleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        if (_db.CurrentUserId is not null) await PostingPermissions.RequireAsync(_db, context.Operator, "sales.hold", cancellationToken);
        var hold = await FindHeldSaleAsync(context, id, cancellationToken);
        if (hold.Status is not (HeldSaleStatus.Held or HeldSaleStatus.Resumed))
            throw AppException.Validation("held_sale_invalid", "Only an active held bill can be voided.");
        if (_db.CurrentUserId is not null && hold.HeldByUserId != context.Operator.Id
            && !await PostingPermissions.HasAsync(_db, context.Operator, "sales.view.all", cancellationToken))
            throw AppException.NotFound("Held bill was not found.");
        hold.Status = HeldSaleStatus.Voided;
        hold.UpdatedAtUtc = DateTimeOffset.UtcNow;
        hold.UpdatedByUserId = context.Operator.Id;
        PostingSupport.AddAudit(_db, context, "sale.hold_void", nameof(HeldSale), hold.Id, hold.HoldNumber);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<HeldSale> FindHeldSaleAsync(PostingContext context, Guid id, CancellationToken cancellationToken) =>
        await _db.HeldSales.FirstOrDefaultAsync(item => item.Id == id && item.StoreId == context.Store.Id && item.BranchId == context.Branch.Id, cancellationToken)
        ?? throw AppException.NotFound("Held bill was not found.");

    private async Task<HeldSaleDetailDto> GetHeldSaleCoreAsync(PostingContext context, HeldSale hold, CancellationToken cancellationToken)
    {
        var customerName = hold.CustomerId is { } customerId
            ? await _db.Customers.Where(item => item.Id == customerId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var items = await _db.HeldSaleItems.Where(item => item.HeldSaleId == hold.Id).OrderBy(item => item.LineNumber)
            .Select(item => new HeldSaleLineDto(item.ProductId, item.ProductUnitId, item.ProductNameSnapshot,
                item.UnitNameSnapshot, item.QuantityMilli, item.UnitPricePaisa, item.DiscountPaisa, item.TaxPaisa, item.LineTotalPaisa))
            .ToListAsync(cancellationToken);
        var lineDiscount = items.Sum(item => item.LineDiscountPaisa);
        return new HeldSaleDetailDto(hold.Id, hold.HoldNumber, hold.CustomerId, hold.Notes,
            Math.Max(0, hold.DiscountPaisa - lineDiscount), hold.GrandTotalPaisa, hold.Status.ToString(), hold.HeldAtUtc, items,
            hold.DeviceRegistrationId);
    }

    public async Task<SaleReturnResultDto> ReverseSaleAsync(Guid id, ReverseSaleRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        if (_db.CurrentUserId is not null)
            await PostingPermissions.RequireAsync(_db, context.Operator, "sales.cancel", cancellationToken);
        var sale = await GetSaleAsync(id, cancellationToken);
        if (!string.Equals(sale.Status, SaleStatus.Posted.ToString(), StringComparison.OrdinalIgnoreCase))
            throw AppException.Validation("sale_not_returnable", "Only a posted sale can be reversed.");
        var lines = sale.Items.Where(item => item.ReturnableQuantityMilli > 0)
            .Select(item => new SaleReturnLineRequest(item.Id, item.ReturnableQuantityMilli, true)).ToArray();
        if (lines.Length == 0)
            throw AppException.Validation("sale_fully_returned", "This sale has no remaining quantity to reverse.");
        return await CreateSaleReturnAsync(new CreateSaleReturnRequest(id, lines,
            Clean(request.Reason) ?? "Full sale reversal", request.RefundMethodId,
            Clean(request.RefundReferenceNumber), Clean(request.Notes)), cancellationToken);
    }

    public async Task<SaleReturnResultDto> CreateSaleReturnAsync(CreateSaleReturnRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Items is null || request.Items.Count == 0)
        {
            throw AppException.Validation("nothing_to_return", "Select at least one line and quantity to return.");
        }

        if (request.Items.Any(item => item.QuantityMilli <= 0))
        {
            throw AppException.Validation("invalid_return_quantity", "Every return quantity must be greater than zero.");
        }

        if (request.Items.Select(item => item.SaleItemId).Distinct().Count() != request.Items.Count)
        {
            throw AppException.Validation("invalid_return_line", "Each invoice line may appear only once in a return.");
        }

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var sale = await _db.Sales.FirstOrDefaultAsync(
            item => item.Id == request.SaleId && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.NotFound("Sale was not found.");
        if (sale.Status != SaleStatus.Posted)
        {
            throw AppException.Validation("sale_not_returnable", "Only posted sales with returnable quantities can be returned.");
        }

        var customer = sale.CustomerId is { } customerId
            ? await _db.Customers.FirstOrDefaultAsync(item => item.Id == customerId && item.StoreId == context.Store.Id, cancellationToken)
            : null;

        var saleItems = await _db.SaleItems.Where(item => item.SaleId == sale.Id).OrderBy(item => item.LineNumber).ToListAsync(cancellationToken);
        var saleItemsById = saleItems.ToDictionary(item => item.Id);

        var priorReturns = await _db.SaleReturns
            .Where(item => item.OriginalSaleId == sale.Id && item.Status == ReturnStatus.Posted && item.ReversalOfSaleReturnId == null)
            .OrderBy(item => item.ReturnDateUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var priorReturnIds = priorReturns.Select(item => item.Id).ToList();
        List<SaleReturnItem> priorReturnItems = priorReturnIds.Count == 0
            ? []
            : await _db.SaleReturnItems
                .Where(item => priorReturnIds.Contains(item.SaleReturnId))
                .OrderBy(item => item.LineNumber)
                .ToListAsync(cancellationToken);

        var originalInvoiceShares = DiscountAllocator.Allocate(
            sale.InvoiceDiscountPaisa,
            saleItems.Select(item => item.NetAmountPaisa).ToArray());
        var lineShareBySaleItem = saleItems.Select((item, index) => new { item.Id, Share = originalInvoiceShares[index] })
            .ToDictionary(item => item.Id, item => item.Share);

        var priorQty = new Dictionary<Guid, long>();
        var priorDiscountAllocated = new Dictionary<Guid, long>();
        var priorLineDiscount = new Dictionary<Guid, long>();
        var priorTax = new Dictionary<Guid, long>();
        var priorCostAllocated = new Dictionary<Guid, long>();

        foreach (var priorReturn in priorReturns)
        {
            foreach (var priorItem in priorReturnItems.Where(item => item.SaleReturnId == priorReturn.Id).OrderBy(item => item.LineNumber))
            {
                if (!saleItemsById.TryGetValue(priorItem.SaleItemId, out var original))
                {
                    continue;
                }

                var share = lineShareBySaleItem[original.Id];
                var allocated = priorDiscountAllocated.GetValueOrDefault(original.Id);
                var before = priorQty.GetValueOrDefault(original.Id);
                var after = before + priorItem.QuantityMilli;
                var remainingShare = Math.Max(0, share - allocated);
                var currentShare = after >= original.QuantityMilli
                    ? remainingShare
                    : Math.Min(remainingShare, MoneyMath.Prorate(share, priorItem.QuantityMilli, original.QuantityMilli));
                priorDiscountAllocated[original.Id] = allocated + currentShare;
                priorQty[original.Id] = after;
                priorLineDiscount[original.Id] = priorLineDiscount.GetValueOrDefault(original.Id) + priorItem.LineDiscountPaisa;
                priorTax[original.Id] = priorTax.GetValueOrDefault(original.Id) + priorItem.TaxPaisa;

                var costBefore = priorCostAllocated.GetValueOrDefault(original.Id);
                var remainingCost = Math.Max(0, original.CostOfGoodsSoldPaisa - costBefore);
                var costShare = after >= original.QuantityMilli
                    ? remainingCost
                    : Math.Min(remainingCost, WeightedAverageCost.ValuePaisa(priorItem.BaseQuantityMilli, original.UnitCostMicroPaisa));
                priorCostAllocated[original.Id] = costBefore + costShare;
            }
        }

        var requestedProductIds = request.Items
            .Select(item => saleItemsById.TryGetValue(item.SaleItemId, out var original) ? original.ProductId : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
        var products = await _db.Products
            .Where(item => requestedProductIds.Contains(item.Id) && item.StoreId == context.Store.Id)
            .ToDictionaryAsync(item => item.Id, cancellationToken);

        var batchTrackedSaleItemIds = saleItems
            .Where(item => products.TryGetValue(item.ProductId, out var product) && product.IsBatchTracked)
            .Select(item => item.Id)
            .ToList();
        var originalBatchMovements = batchTrackedSaleItemIds.Count == 0
            ? []
            : await _db.StockMovements
                .Where(item => item.SourceDocumentType == DocumentType.Sale
                               && item.SourceDocumentId == sale.Id
                               && item.ProductBatchId != null
                               && item.SourceLineId != null
                               && batchTrackedSaleItemIds.Contains(item.SourceLineId.Value))
                .OrderBy(item => item.CreatedAtUtc)
                .ThenByDescending(item => item.BalanceAfterMilli)
                .ThenBy(item => item.Id)
                .ToListAsync(cancellationToken);
        var priorReturnItemToSaleItem = priorReturnItems.ToDictionary(item => item.Id, item => item.SaleItemId);
        var priorReturnItemIds = priorReturnItemToSaleItem.Keys.ToList();
        var priorRestoreMovements = priorReturnIds.Count == 0 || priorReturnItemIds.Count == 0
            ? []
            : await _db.StockMovements
                .Where(item => item.SourceDocumentType == DocumentType.SaleReturn
                               && priorReturnIds.Contains(item.SourceDocumentId!.Value)
                               && item.MovementType == StockMovementType.SaleReturn
                               && item.ProductBatchId != null
                               && item.SourceLineId != null
                               && priorReturnItemIds.Contains(item.SourceLineId.Value))
                .ToListAsync(cancellationToken);
        var priorRestoredByBatch = new Dictionary<(Guid SaleItemId, Guid BatchId), long>();
        foreach (var movement in priorRestoreMovements)
        {
            if (movement.SourceLineId is { } sourceLineId
                && movement.ProductBatchId is { } batchId
                && priorReturnItemToSaleItem.TryGetValue(sourceLineId, out var saleItemId))
            {
                var key = (saleItemId, batchId);
                priorRestoredByBatch[key] = checked(priorRestoredByBatch.GetValueOrDefault(key) + movement.QuantityInMilli);
            }
        }

        var referencedBatchIds = originalBatchMovements
            .Where(item => item.ProductBatchId is not null)
            .Select(item => item.ProductBatchId!.Value)
            .Distinct()
            .ToList();
        var referencedBatches = referencedBatchIds.Count == 0
            ? new Dictionary<Guid, ProductBatch>()
            : await _db.ProductBatches
                .Where(item => item.BranchId == context.Branch.Id && referencedBatchIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, cancellationToken);

        var returnPlans = new List<ReturnLinePlan>(request.Items.Count);
        long subtotal = 0;
        long taxTotal = 0;
        long inventoryRestored = 0;

        foreach (var requestLine in request.Items)
        {
            if (!saleItemsById.TryGetValue(requestLine.SaleItemId, out var original))
            {
                throw AppException.Validation("invalid_return_line", "A return line does not belong to the selected sale.");
            }

            if (!products.TryGetValue(original.ProductId, out var product))
            {
                throw AppException.Validation("invalid_return_line", "The product on a return line was not found.");
            }

            var beforeQty = priorQty.GetValueOrDefault(original.Id);
            var remainingQty = original.QuantityMilli - beforeQty;
            if (requestLine.QuantityMilli > remainingQty)
            {
                throw AppException.Validation("invalid_return_quantity", $"Return quantity for {original.ProductNameSnapshot} exceeds the remaining returnable quantity.");
            }

            var afterQty = beforeQty + requestLine.QuantityMilli;
            var baseQuantity = QuantityMath.ToBaseQuantityMilli(
                requestLine.QuantityMilli,
                original.ConversionNumerator,
                original.ConversionDenominator);
            if (baseQuantity <= 0)
            {
                throw AppException.Validation("invalid_return_quantity", "The return quantity is too small after unit conversion.");
            }

            var share = lineShareBySaleItem[original.Id];
            var allocatedDiscount = priorDiscountAllocated.GetValueOrDefault(original.Id);
            var remainingShare = Math.Max(0, share - allocatedDiscount);
            var invoiceDiscountShare = afterQty == original.QuantityMilli
                ? remainingShare
                : Math.Min(remainingShare, MoneyMath.Prorate(share, requestLine.QuantityMilli, original.QuantityMilli));

            var remainingLineDiscount = original.LineDiscountPaisa - priorLineDiscount.GetValueOrDefault(original.Id);
            var lineDiscount = afterQty == original.QuantityMilli
                ? remainingLineDiscount
                : Math.Min(remainingLineDiscount, MoneyMath.Prorate(original.LineDiscountPaisa, requestLine.QuantityMilli, original.QuantityMilli));
            lineDiscount = Math.Max(0, lineDiscount);

            var gross = MoneyMath.LineAmount(requestLine.QuantityMilli, original.UnitPricePaisa);
            if (lineDiscount > gross)
            {
                lineDiscount = gross;
            }

            var net = checked(gross - lineDiscount);
            var remainingTax = Math.Max(0, original.TaxPaisa - priorTax.GetValueOrDefault(original.Id));
            var tax = afterQty == original.QuantityMilli
                ? remainingTax
                : Math.Min(remainingTax, MoneyMath.TaxAmount(net, original.TaxRateBasisPoints));
            var netRevenue = checked(net - invoiceDiscountShare);
            if (netRevenue < 0)
            {
                netRevenue = 0;
                invoiceDiscountShare = net;
            }

            var restock = requestLine.RestockInventory && product.IsStockTracked;
            var allocatedCost = priorCostAllocated.GetValueOrDefault(original.Id);
            var remainingCost = Math.Max(0, original.CostOfGoodsSoldPaisa - allocatedCost);
            var costShare = afterQty == original.QuantityMilli
                ? remainingCost
                : Math.Min(remainingCost, WeightedAverageCost.ValuePaisa(baseQuantity, original.UnitCostMicroPaisa));
            var restoredCost = restock ? costShare : 0;
            var batchRestores = new List<BatchAllocation>();
            if (restock && product.IsBatchTracked)
            {
                var movements = originalBatchMovements
                    .Where(item => item.SourceLineId == original.Id && item.ProductBatchId is not null)
                    .ToList();
                if (movements.Count == 0)
                {
                    throw AppException.Validation("batch_history_missing", $"The original sale line for {product.Name} has no batch allocation history.");
                }

                var consumedByBatch = movements
                    .GroupBy(item => item.ProductBatchId!.Value)
                    .ToDictionary(group => group.Key, group => group.Sum(item => item.QuantityOutMilli));
                var restoreQuantity = baseQuantity;
                foreach (var movement in movements)
                {
                    if (restoreQuantity == 0)
                    {
                        break;
                    }

                    var batchId = movement.ProductBatchId!.Value;
                    if (!referencedBatches.TryGetValue(batchId, out var batch))
                    {
                        throw AppException.Conflict("batch_not_found", $"A batch consumed by the original sale line for {product.Name} was not found.");
                    }

                    if (!consumedByBatch.Remove(batchId, out var consumed))
                    {
                        continue;
                    }

                    var alreadyRestored = priorRestoredByBatch.GetValueOrDefault((original.Id, batchId));
                    var available = Math.Max(0, consumed - alreadyRestored);
                    var take = Math.Min(available, restoreQuantity);
                    if (take <= 0)
                    {
                        continue;
                    }

                    batchRestores.Add(new BatchAllocation(batch, take));
                    restoreQuantity -= take;
                }

                if (restoreQuantity > 0)
                {
                    throw AppException.Conflict("batch_return_exceeds_sold", $"The return quantity for {product.Name} exceeds the batch quantities sold.");
                }
            }

            subtotal = checked(subtotal + netRevenue);
            taxTotal = checked(taxTotal + tax);
            inventoryRestored = checked(inventoryRestored + restoredCost);

            priorQty[original.Id] = afterQty;
            priorDiscountAllocated[original.Id] = allocatedDiscount + invoiceDiscountShare;
            priorLineDiscount[original.Id] = priorLineDiscount.GetValueOrDefault(original.Id) + lineDiscount;
            priorTax[original.Id] = priorTax.GetValueOrDefault(original.Id) + tax;
            priorCostAllocated[original.Id] = allocatedCost + costShare;

            returnPlans.Add(new ReturnLinePlan(
                original,
                product,
                requestLine.QuantityMilli,
                baseQuantity,
                gross,
                lineDiscount,
                net,
                original.TaxRateBasisPoints,
                tax,
                net + tax,
                invoiceDiscountShare,
                netRevenue,
                restock,
                original.UnitCostMicroPaisa,
                restoredCost,
                batchRestores));
        }

        var grandTotal = checked(subtotal + taxTotal);
        PaymentMethod? refundMethod = null;
        string? refundReference = null;
        long refunded = 0;
        long credit = 0;
        if (request.RefundMethodId is { } refundMethodId)
        {
            refundMethod = await _db.PaymentMethods.FirstOrDefaultAsync(
                item => item.Id == refundMethodId && item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive,
                cancellationToken) ?? throw AppException.Validation("payment_method_invalid", "Select an active refund method.");

            // External refunds can never return more cash/value than the customer actually
            // tendered on the original sale, less any value already refunded externally.
            // Any excess return value automatically becomes customer credit/advance.
            var originalExternalValue = checked(sale.PaidTotalPaisa + sale.AdvanceAppliedPaisa);
            var refundCapacity = Math.Max(0, Math.Min(sale.GrandTotalPaisa, originalExternalValue) - priorReturns.Sum(item => item.RefundedPaisa));
            refunded = Math.Min(grandTotal, refundCapacity);
            credit = checked(grandTotal - refunded);
            refundReference = Clean(request.RefundReferenceNumber);
            if (refunded > 0 && refundMethod.RequiresReference && refundReference is null)
            {
                throw AppException.Validation("reference_required", $"A reference is required for {refundMethod.Name}.");
            }
        }
        else
        {
            credit = grandTotal;
            refunded = 0;
        }

        if (credit > 0 && customer is null)
        {
            if (request.RefundMethodId is not null && refunded < grandTotal)
            {
                throw AppException.Validation("refund_exceeds_paid_amount", "Refund cannot exceed the amount originally paid by this walk-in customer.");
            }

            throw AppException.Validation("walk_in_refund_required", "A walk-in return must be refunded in full using a refund method.");
        }

        CashSession? cashSession = null;
        if (refunded > 0 && refundMethod is { IsCashDrawer: true })
        {
            cashSession = await PostingSupport.GetOpenCashSessionAsync(_db, context.Store.Id, context.Branch.Id, cancellationToken);
            await PostingSupport.EnsureCashAvailableAsync(_db, cashSession, refunded, cancellationToken);
        }

        var hasReturnJournal = subtotal > 0 || taxTotal > 0 || inventoryRestored > 0;
        Guid periodId = Guid.Empty;
        if (hasReturnJournal || refunded > 0)
        {
            periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
        }

        var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);
        var returnNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.SaleReturn, cancellationToken);
        var returnJournalNumber = hasReturnJournal
            ? await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken)
            : null;
        var refundPaymentNumber = refunded > 0
            ? await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.Payment, cancellationToken)
            : null;
        var refundJournalNumber = refunded > 0
            ? await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken)
            : null;

        var saleReturn = new SaleReturn
        {
            StoreId = context.Store.Id,
            BranchId = context.Branch.Id,
            DocumentNumber = returnNumber,
            OriginalSaleId = sale.Id,
            CustomerId = sale.CustomerId,
            CashSessionId = cashSession?.Id,
            ProcessedByUserId = context.Operator.Id,
            ReturnDateUtc = now,
            Reason = Clean(request.Reason),
            SubtotalPaisa = subtotal,
            TaxTotalPaisa = taxTotal,
            GrandTotalPaisa = grandTotal,
            RefundedPaisa = refunded,
            CreditPaisa = credit,
            InventoryCostRestoredPaisa = inventoryRestored,
            Status = ReturnStatus.Posted,
            Notes = Clean(request.Notes),
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id,
            RowVersion = 1
        };
        _db.SaleReturns.Add(saleReturn);

        var trackedReturnProductIds = returnPlans.Where(plan => plan.RestockInventory).Select(plan => plan.Product.Id).Distinct().ToList();
        var balances = await _db.StockBalances
            .Where(balance => balance.BranchId == context.Branch.Id && trackedReturnProductIds.Contains(balance.ProductId))
            .ToDictionaryAsync(balance => balance.ProductId, cancellationToken);

        for (var index = 0; index < returnPlans.Count; index++)
        {
            var plan = returnPlans[index];
            var returnItem = new SaleReturnItem
            {
                SaleReturnId = saleReturn.Id,
                LineNumber = index + 1,
                SaleItemId = plan.OriginalSaleItem.Id,
                ProductId = plan.OriginalSaleItem.ProductId,
                ProductUnitId = plan.OriginalSaleItem.ProductUnitId,
                ProductBatchId = plan.BatchRestores.Count == 1 ? plan.BatchRestores[0].Batch.Id : plan.OriginalSaleItem.ProductBatchId,
                ProductNameSnapshot = plan.OriginalSaleItem.ProductNameSnapshot,
                UnitNameSnapshot = plan.OriginalSaleItem.UnitNameSnapshot,
                QuantityMilli = plan.QuantityMilli,
                BaseQuantityMilli = plan.BaseQuantityMilli,
                UnitPricePaisa = plan.OriginalSaleItem.UnitPricePaisa,
                GrossAmountPaisa = plan.GrossAmountPaisa,
                LineDiscountPaisa = plan.LineDiscountPaisa,
                NetAmountPaisa = plan.NetAmountPaisa,
                InvoiceDiscountSharePaisa = plan.InvoiceDiscountSharePaisa,
                NetRevenuePaisa = plan.NetRevenuePaisa,
                TaxRateBasisPoints = plan.TaxRateBasisPoints,
                TaxPaisa = plan.TaxPaisa,
                LineTotalPaisa = plan.LineTotalPaisa,
                RestockInventory = plan.RestockInventory,
                UnitCostMicroPaisa = plan.UnitCostMicroPaisa,
                InventoryCostRestoredPaisa = plan.InventoryCostRestoredPaisa
            };
            _db.SaleReturnItems.Add(returnItem);

            if (plan.RestockInventory)
            {
                if (!balances.TryGetValue(plan.Product.Id, out var balance))
                {
                    balance = new StockBalance
                    {
                        BranchId = context.Branch.Id,
                        ProductId = plan.Product.Id,
                        QuantityMilli = 0,
                        AverageCostMicroPaisa = 0,
                        UpdatedAtUtc = now,
                        RowVersion = 1
                    };
                    _db.StockBalances.Add(balance);
                    balances[plan.Product.Id] = balance;
                }

                var balanceBefore = balance.QuantityMilli;
                var newAverage = WeightedAverageCost.ApplyReceipt(
                    balance.QuantityMilli,
                    balance.AverageCostMicroPaisa,
                    plan.BaseQuantityMilli,
                    plan.InventoryCostRestoredPaisa);
                balance.QuantityMilli = checked(balance.QuantityMilli + plan.BaseQuantityMilli);
                balance.AverageCostMicroPaisa = newAverage;
                balance.UpdatedAtUtc = now;

                if (plan.BatchRestores.Count == 0)
                {
                    _db.StockMovements.Add(new StockMovement
                    {
                        StoreId = context.Store.Id,
                        BranchId = context.Branch.Id,
                        ProductId = plan.Product.Id,
                        MovementType = StockMovementType.SaleReturn,
                        QuantityInMilli = plan.BaseQuantityMilli,
                        QuantityOutMilli = 0,
                        UnitCostMicroPaisa = plan.UnitCostMicroPaisa,
                        TotalCostPaisa = plan.InventoryCostRestoredPaisa,
                        BalanceAfterMilli = balance.QuantityMilli,
                        SourceDocumentType = DocumentType.SaleReturn,
                        SourceDocumentId = saleReturn.Id,
                        SourceDocumentNumber = returnNumber,
                        SourceLineId = returnItem.Id,
                        OccurredAtUtc = now,
                        CreatedAtUtc = now,
                        CreatedByUserId = context.Operator.Id
                    });
                }
                else
                {
                    var balanceCursor = balanceBefore;
                    var remainingRestoreCost = plan.InventoryCostRestoredPaisa;
                    for (var restoreIndex = 0; restoreIndex < plan.BatchRestores.Count; restoreIndex++)
                    {
                        var restore = plan.BatchRestores[restoreIndex];
                        var isLast = restoreIndex == plan.BatchRestores.Count - 1;
                        var movementCost = isLast
                            ? remainingRestoreCost
                            : Math.Min(remainingRestoreCost, WeightedAverageCost.ValuePaisa(restore.QuantityMilli, plan.UnitCostMicroPaisa));
                        remainingRestoreCost -= movementCost;
                        BatchSupport.Restore(restore.Batch, restore.QuantityMilli, now, context.Operator.Id);
                        balanceCursor += restore.QuantityMilli;
                        _db.StockMovements.Add(new StockMovement
                        {
                            StoreId = context.Store.Id,
                            BranchId = context.Branch.Id,
                            ProductId = plan.Product.Id,
                            ProductBatchId = restore.Batch.Id,
                            MovementType = StockMovementType.SaleReturn,
                            QuantityInMilli = restore.QuantityMilli,
                            QuantityOutMilli = 0,
                            UnitCostMicroPaisa = plan.UnitCostMicroPaisa,
                            TotalCostPaisa = movementCost,
                            BalanceAfterMilli = balanceCursor,
                            SourceDocumentType = DocumentType.SaleReturn,
                            SourceDocumentId = saleReturn.Id,
                            SourceDocumentNumber = returnNumber,
                            SourceLineId = returnItem.Id,
                            OccurredAtUtc = now,
                            CreatedAtUtc = now,
                            CreatedByUserId = context.Operator.Id
                        });
                    }
                }
            }
        }

        var accountsReceivableId = PostingSupport.RequireAccount(accounts, AccountCodes.AccountsReceivable);
        JournalEntry? returnJournal = null;
        if (returnJournalNumber is not null)
        {
            var journalLines = new List<JournalDraftLine>();
            if (subtotal > 0)
            {
                journalLines.Add(new JournalDraftLine(
                    PostingSupport.RequireAccount(accounts, AccountCodes.SalesReturns),
                    subtotal,
                    0,
                    Description: "Sales return"));
            }

            if (taxTotal > 0)
            {
                journalLines.Add(new JournalDraftLine(
                    PostingSupport.RequireAccount(accounts, AccountCodes.TaxPayable),
                    taxTotal,
                    0,
                    Description: "Sales tax reversed"));
            }

            if (grandTotal > 0)
            {
                journalLines.Add(new JournalDraftLine(
                    accountsReceivableId,
                    0,
                    grandTotal,
                    CustomerId: customer?.Id,
                    Description: "Customer return credit"));
            }

            if (inventoryRestored > 0)
            {
                journalLines.Add(new JournalDraftLine(
                    PostingSupport.RequireAccount(accounts, AccountCodes.Inventory),
                    inventoryRestored,
                    0,
                    Description: "Inventory restored"));
                journalLines.Add(new JournalDraftLine(
                    PostingSupport.RequireAccount(accounts, AccountCodes.CostOfGoodsSold),
                    0,
                    inventoryRestored,
                    Description: "Cost of goods sold reversed"));
            }

            returnJournal = PostingSupport.AddJournal(
                _db,
                context,
                periodId,
                returnJournalNumber,
                DocumentType.SaleReturn,
                saleReturn.Id,
                returnNumber,
                $"Sale return {returnNumber} for {sale.DocumentNumber}",
                journalLines);
        }

        long customerRunningBalance = customer?.BalancePaisa ?? 0;
        if (customer is not null && grandTotal > 0)
        {
            customerRunningBalance = checked(customerRunningBalance - grandTotal);
            _db.CustomerLedgerEntries.Add(new CustomerLedgerEntry
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                CustomerId = customer.Id,
                EntryDateUtc = now,
                EntryType = CustomerLedgerEntryType.SalesReturn,
                DebitPaisa = 0,
                CreditPaisa = grandTotal,
                BalanceAfterPaisa = customerRunningBalance,
                DocumentType = DocumentType.SaleReturn,
                DocumentId = saleReturn.Id,
                DocumentNumber = returnNumber,
                JournalEntryId = returnJournal?.Id,
                Notes = $"Return {returnNumber} for {sale.DocumentNumber}",
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });
        }

        if (refunded > 0 && refundMethod is not null && refundPaymentNumber is not null && refundJournalNumber is not null)
        {
            var refundPayment = new Payment
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                DocumentNumber = refundPaymentNumber,
                Purpose = PaymentPurpose.SaleRefund,
                Direction = PaymentDirection.MoneyOut,
                PaymentMethodId = refundMethod.Id,
                AmountPaisa = refunded,
                PaidAtUtc = now,
                CashSessionId = refundMethod.IsCashDrawer ? cashSession?.Id : null,
                CustomerId = sale.CustomerId,
                SaleReturnId = saleReturn.Id,
                ReferenceNumber = refundReference,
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
                refundJournalNumber,
                DocumentType.Payment,
                refundPayment.Id,
                refundPaymentNumber,
                $"Sale refund {refundPaymentNumber} for {returnNumber}",
                [
                    new JournalDraftLine(accountsReceivableId, refunded, 0, CustomerId: customer?.Id, Description: "Return refund debited to receivable"),
                    new JournalDraftLine(refundMethod.AccountId, 0, refunded, Description: $"{refundMethod.Name} refund paid")
                ])!;

            if (customer is not null)
            {
                customerRunningBalance = checked(customerRunningBalance + refunded);
                _db.CustomerLedgerEntries.Add(new CustomerLedgerEntry
                {
                    StoreId = context.Store.Id,
                    BranchId = context.Branch.Id,
                    CustomerId = customer.Id,
                    EntryDateUtc = now,
                    EntryType = CustomerLedgerEntryType.RefundPaid,
                    DebitPaisa = refunded,
                    CreditPaisa = 0,
                    BalanceAfterPaisa = customerRunningBalance,
                    DocumentType = DocumentType.Payment,
                    DocumentId = refundPayment.Id,
                    DocumentNumber = refundPaymentNumber,
                    PaymentId = refundPayment.Id,
                    JournalEntryId = refundJournal.Id,
                    Notes = $"Refund for {returnNumber}",
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id
                });
            }

            if (refundMethod.IsCashDrawer && cashSession is not null)
            {
                _db.CashTransactions.Add(new CashTransaction
                {
                    StoreId = context.Store.Id,
                    BranchId = context.Branch.Id,
                    CashRegisterId = cashSession.CashRegisterId,
                    CashSessionId = cashSession.Id,
                    TransactionType = CashTransactionType.SaleRefund,
                    Direction = CashFlowDirection.Out,
                    AmountPaisa = refunded,
                    OccurredAtUtc = now,
                    SourceDocumentType = DocumentType.SaleReturn,
                    SourceDocumentId = saleReturn.Id,
                    SourceDocumentNumber = returnNumber,
                    PaymentId = refundPayment.Id,
                    Description = $"Cash refund {returnNumber}",
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id
                });
            }
        }

        if (customer is not null)
        {
            customer.BalancePaisa = customerRunningBalance;
            customer.UpdatedAtUtc = now;
            customer.UpdatedByUserId = context.Operator.Id;
        }

        var fullyReturned = saleItems.All(item => priorQty.GetValueOrDefault(item.Id) >= item.QuantityMilli);
        if (fullyReturned)
        {
            sale.Status = SaleStatus.Reversed;
            sale.UpdatedAtUtc = now;
            sale.UpdatedByUserId = context.Operator.Id;
        }

        PostingSupport.AddAudit(_db, context, "sale_return.post", nameof(SaleReturn), saleReturn.Id, $"{returnNumber}: {grandTotal} paisa");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new SaleReturnResultDto(
            saleReturn.Id,
            returnNumber,
            sale.DocumentNumber,
            grandTotal,
            refunded,
            credit,
            inventoryRestored,
            customer?.Name,
            now);
    }

    private async Task<List<ResolvedSaleLine>> ResolveSaleLinesAsync(
        PostingContext context,
        CreateSaleRequest request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var productIds = request.Items.Select(item => item.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Where(product => productIds.Contains(product.Id) && product.StoreId == context.Store.Id && !product.IsDeleted)
            .ToDictionaryAsync(product => product.Id, cancellationToken);

        var productUnits = await _db.ProductUnits
            .Where(unit => productIds.Contains(unit.ProductId))
            .ToListAsync(cancellationToken);
        var productUnitById = productUnits.ToDictionary(unit => unit.Id);
        var units = await _db.Units.ToDictionaryAsync(unit => unit.Id, cancellationToken);

        var prices = await _db.ProductPrices
            .Where(price => productIds.Contains(price.ProductId)
                            && (price.PriceType == PriceType.Retail || price.PriceType == PriceType.MinimumSale)
                            && price.IsActive
                            && price.EffectiveFromUtc <= now
                            && (price.EffectiveToUtc == null || price.EffectiveToUtc > now))
            .OrderByDescending(price => price.EffectiveFromUtc)
            .ToListAsync(cancellationToken);
        var priceByUnit = prices
            .Where(price => price.PriceType == PriceType.Retail)
            .GroupBy(price => price.ProductUnitId)
            .ToDictionary(group => group.Key, group => group.First().AmountPaisa);
        var minimumPriceByUnit = prices
            .Where(price => price.PriceType == PriceType.MinimumSale)
            .GroupBy(price => price.ProductUnitId)
            .ToDictionary(group => group.Key, group => group.First().AmountPaisa);

        var resolved = new List<ResolvedSaleLine>(request.Items.Count);
        foreach (var line in request.Items)
        {
            if (!products.TryGetValue(line.ProductId, out var product))
            {
                throw AppException.Validation("product_invalid", "A product on the sale was not found.");
            }

            if (!product.IsActive)
            {
                throw AppException.Validation("product_inactive", $"{product.Name} is inactive and cannot be sold.");
            }

            ProductUnit? productUnit;
            if (line.ProductUnitId is { } unitId)
            {
                productUnitById.TryGetValue(unitId, out productUnit);
                if (productUnit is null || productUnit.ProductId != product.Id || !productUnit.IsActive)
                {
                    throw AppException.Validation("product_unit_invalid", $"The selected unit is not valid for {product.Name}.");
                }
            }
            else
            {
                productUnit = productUnits
                    .Where(unit => unit.ProductId == product.Id && unit.IsActive)
                    .OrderByDescending(unit => unit.IsDefaultSaleUnit)
                    .ThenByDescending(unit => unit.IsBaseUnit)
                    .FirstOrDefault()
                    ?? throw AppException.Validation("product_unit_invalid", $"No active sale unit exists for {product.Name}.");
            }

            if (!units.TryGetValue(productUnit.UnitId, out var unit))
            {
                throw AppException.Validation("product_unit_invalid", $"Unit metadata is missing for {product.Name}.");
            }

            if (line.QuantityMilli <= 0)
            {
                throw AppException.Validation("quantity_invalid", "Every sale line must have a positive quantity.");
            }

            var baseQuantity = QuantityMath.ToBaseQuantityMilli(
                line.QuantityMilli,
                productUnit.ConversionNumerator,
                productUnit.ConversionDenominator);
            if (baseQuantity <= 0)
            {
                throw AppException.Validation("quantity_invalid", "The quantity is too small after unit conversion.");
            }

            var unitPrice = line.UnitPricePaisa ?? priceByUnit.GetValueOrDefault(productUnit.Id);
            resolved.Add(new ResolvedSaleLine(
                product,
                productUnit,
                unit,
                line.QuantityMilli,
                baseQuantity,
                unitPrice,
                line.LineDiscountPaisa,
                minimumPriceByUnit.TryGetValue(productUnit.Id, out var minimumPrice) ? minimumPrice : null));
        }

        return resolved;
    }

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private async Task EnforceDiscountLimitAsync(User user, SaleCalculation calculation, CancellationToken cancellationToken)
    {
        var discount = checked(calculation.LineDiscountTotalPaisa + calculation.InvoiceDiscountPaisa);
        if (discount == 0 || await PostingPermissions.IsOwnerAsync(_db, user, cancellationToken)) return;
        if ((Int128)discount * 100 > (Int128)calculation.SubtotalPaisa * user.MaximumDiscountPercent)
            throw AppException.Validation("discount_limit_exceeded",
                $"The cashier discount limit is {user.MaximumDiscountPercent}% of the pre-discount sale amount.");
    }

    private async Task EnforceMinimumPriceAsync(
        PostingContext context,
        IReadOnlyList<ResolvedSaleLine> lines,
        CancellationToken cancellationToken)
    {
        var belowMinimum = lines.FirstOrDefault(line =>
            line.MinimumSalePaisa is { } minimum && minimum > 0 && line.UnitPricePaisa < minimum);
        if (belowMinimum is null)
        {
            return;
        }

        if (_db.CurrentUserId is not null
            && !await PostingPermissions.HasAsync(_db, context.Operator, "sales.price.override", cancellationToken))
        {
            throw new AppException(
                "minimum_price_override_required",
                $"{belowMinimum.Product.Name} cannot be sold below its minimum sale price without the price override permission.",
                403);
        }
    }

    private sealed record ResolvedSaleLine(
        Product Product,
        ProductUnit ProductUnit,
        Unit Unit,
        long QuantityMilli,
        long BaseQuantityMilli,
        long UnitPricePaisa,
        long LineDiscountPaisa,
        long? MinimumSalePaisa);

    private sealed record ResolvedTender(
        TenderRequest Request,
        PaymentMethod Method,
        string? ReferenceNumber,
        long ChangePaisa);

    private sealed record IssuePlan(
        long BalanceBeforeMilli,
        long UnitCostMicroPaisa,
        long CogsPaisa,
        long BalanceAfterMilli,
        long AverageAfterMicroPaisa,
        IReadOnlyList<BatchAllocation> BatchAllocations);

    private sealed record ReturnLinePlan(
        SaleItem OriginalSaleItem,
        Product Product,
        long QuantityMilli,
        long BaseQuantityMilli,
        long GrossAmountPaisa,
        long LineDiscountPaisa,
        long NetAmountPaisa,
        int TaxRateBasisPoints,
        long TaxPaisa,
        long LineTotalPaisa,
        long InvoiceDiscountSharePaisa,
        long NetRevenuePaisa,
        bool RestockInventory,
        long UnitCostMicroPaisa,
        long InventoryCostRestoredPaisa,
        IReadOnlyList<BatchAllocation> BatchRestores);
}
