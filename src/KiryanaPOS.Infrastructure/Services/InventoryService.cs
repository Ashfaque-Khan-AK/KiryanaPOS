using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Inventory;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

public sealed class InventoryService : IInventoryService
{
    private readonly KiryanaDbContext _db;
    private readonly INumberSequenceAllocator _allocator;

    public InventoryService(KiryanaDbContext db, INumberSequenceAllocator allocator)
    {
        _db = db;
        _allocator = allocator;
    }

    public async Task<IReadOnlyList<StockMovementDto>> GetMovementsAsync(Guid? productId, CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var query = from movement in _db.StockMovements
                    join product in _db.Products on movement.ProductId equals product.Id
                    where movement.StoreId == context.Store.Id && movement.BranchId == context.Branch.Id
                    select new
                    {
                        Movement = movement,
                        ProductName = product.Name,
                        BatchNumber = movement.ProductBatchId == null
                            ? null
                            : _db.ProductBatches.Where(batch => batch.Id == movement.ProductBatchId).Select(batch => batch.BatchNumber).FirstOrDefault()
                    };
        if (productId is { } id) query = query.Where(item => item.Movement.ProductId == id);
        return await query.OrderByDescending(item => item.Movement.OccurredAtUtc).ThenByDescending(item => item.Movement.Id).Take(200)
            .Select(item => new StockMovementDto(item.Movement.Id, item.Movement.ProductId, item.ProductName,
                item.Movement.MovementType.ToString(), item.Movement.QuantityInMilli, item.Movement.QuantityOutMilli,
                item.Movement.BalanceAfterMilli, item.Movement.TotalCostPaisa, item.Movement.OccurredAtUtc,
                item.Movement.SourceDocumentNumber, item.Movement.ProductBatchId, item.BatchNumber))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProductBatchDto>> GetBatchesAsync(Guid? productId, bool includeEmpty = true, CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var query = from batch in _db.ProductBatches
                    join product in _db.Products on batch.ProductId equals product.Id
                    where batch.BranchId == context.Branch.Id && product.StoreId == context.Store.Id
                    select new { Batch = batch, ProductName = product.Name };
        if (productId is { } id)
        {
            query = query.Where(item => item.Batch.ProductId == id);
        }

        if (!includeEmpty)
        {
            query = query.Where(item => item.Batch.RemainingQuantityMilli > 0);
        }

        var today = context.BusinessDate;
        var rows = await query
            .OrderBy(item => item.Batch.ExpiryDate == null)
            .ThenBy(item => item.Batch.ExpiryDate)
            .ThenBy(item => item.ProductName)
            .ThenBy(item => item.Batch.BatchNumber)
            .Take(500)
            .ToListAsync(cancellationToken);
        return rows.Select(item => new ProductBatchDto(
            item.Batch.Id,
            item.Batch.BranchId,
            item.Batch.ProductId,
            item.ProductName,
            item.Batch.BatchNumber,
            item.Batch.ManufacturingDate,
            item.Batch.ExpiryDate,
            item.Batch.ReceivedQuantityMilli,
            item.Batch.RemainingQuantityMilli,
            item.Batch.IsActive,
            item.Batch.ExpiryDate is { } expiry && expiry < today)).ToList();
    }

    public async Task<InventoryBatchReportDto> GetBatchReportAsync(int withinDays = 30, CancellationToken cancellationToken = default)
    {
        var boundedDays = Math.Clamp(withinDays, 1, 365);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var all = await GetBatchesAsync(null, true, cancellationToken);
        var today = context.BusinessDate;
        var threshold = today.AddDays(boundedDays);
        var expiring = all
            .Where(item => item.RemainingQuantityMilli > 0 && item.ExpiryDate is { } expiry && expiry >= today && expiry <= threshold)
            .ToArray();
        var expired = all
            .Where(item => item.RemainingQuantityMilli > 0 && item.ExpiryDate is { } expiry && expiry < today)
            .ToArray();
        return new InventoryBatchReportDto(expiring, expired, all);
    }

    public async Task<StockAdjustmentResultDto> CreateAdjustmentAsync(CreateStockAdjustmentRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Enum.TryParse<AdjustmentType>(request.AdjustmentType, true, out var type)
            || type is not (AdjustmentType.Increase or AdjustmentType.Decrease or AdjustmentType.Damage or AdjustmentType.Expiry))
            throw AppException.Validation("adjustment_type_invalid", "Choose increase, decrease, damage or expiry.");
        var reason = (request.Reason ?? string.Empty).Trim();
        if (reason.Length is < 1 or > 512 || request.Notes?.Length > 1000 || request.Items is null || request.Items.Count == 0)
            throw AppException.Validation("adjustment_invalid", "A reason and at least one stock item are required.");
        if (request.Items.Any(item => item is null || item.QuantityMilli <= 0 || item.UnitCostPaisa < 0)
            || request.Items.Select(item => item.ProductId).Distinct().Count() != request.Items.Count)
            throw AppException.Validation("adjustment_items_invalid", "Quantities must be positive and products cannot repeat in one adjustment.");
        if (type == AdjustmentType.Increase && request.Items.Any(item => item.UnitCostPaisa is null))
            throw AppException.Validation("adjustment_cost_required", "Unit cost is required when increasing stock.");

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var productIds = request.Items.Select(item => item.ProductId).ToArray();
        var products = await _db.Products.Where(item => item.StoreId == context.Store.Id && !item.IsDeleted && productIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        if (products.Count != request.Items.Count) throw AppException.Validation("product_invalid", "One or more products were not found in this store.");
        if (products.Values.Any(product => !product.IsStockTracked))
            throw AppException.Validation("stock_not_tracked", "Non-stock products cannot receive stock adjustments.");

        var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
        var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);
        var documentNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.StockAdjustment, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var header = new StockAdjustment
        {
            StoreId = context.Store.Id, BranchId = context.Branch.Id, DocumentNumber = documentNumber,
            AdjustmentType = type, AdjustmentDateUtc = now, Reason = reason, Notes = request.Notes?.Trim(),
            Status = AdjustmentStatus.Posted, PostedAtUtc = now, PostedByUserId = context.Operator.Id,
            CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
        };
        _db.StockAdjustments.Add(header);

        long totalCost = 0;
        var createdItemCount = 0;
        var lowStockCandidates = new List<(Product Product, long QuantityMilli, long ReorderLevelMilli)>();
        foreach (var line in request.Items)
        {
            var product = products[line.ProductId];
            var balance = await _db.StockBalances.FirstOrDefaultAsync(item => item.BranchId == context.Branch.Id && item.ProductId == product.Id, cancellationToken);
            if (balance is null)
            {
                balance = new StockBalance { BranchId = context.Branch.Id, ProductId = product.Id, UpdatedAtUtc = now, RowVersion = 1 };
                _db.StockBalances.Add(balance);
            }

            var incoming = type == AdjustmentType.Increase;
            if (!incoming && line.QuantityMilli > balance.QuantityMilli)
                throw AppException.Validation("insufficient_stock", $"{product.Name} does not have enough stock for this adjustment.");

            var allocations = new List<BatchAllocation>();
            if (product.IsBatchTracked)
            {
                if (incoming)
                {
                    ProductBatch batch;
                    if (line.ProductBatchId is { } batchId)
                    {
                        batch = await BatchSupport.FindAsync(_db, context.Branch.Id, product.Id, batchId, cancellationToken)
                            ?? throw AppException.Validation("batch_not_found", $"The selected batch for {product.Name} was not found.");
                        BatchSupport.Receive(batch, line.QuantityMilli, now, context.Operator.Id);
                    }
                    else
                    {
                        batch = await BatchSupport.GetOrCreateForReceiptAsync(
                            _db, context.Branch.Id, product, line.BatchNumber, line.ManufacturingDate, line.ExpiryDate,
                            now, context.Operator.Id, cancellationToken);
                        BatchSupport.Receive(batch, line.QuantityMilli, now, context.Operator.Id);
                    }

                    allocations.Add(new BatchAllocation(batch, line.QuantityMilli));
                }
                else if (line.ProductBatchId is { } batchId)
                {
                    var batch = await BatchSupport.FindAsync(_db, context.Branch.Id, product.Id, batchId, cancellationToken)
                        ?? throw AppException.Validation("batch_not_found", $"The selected batch for {product.Name} was not found.");
                    BatchSupport.Issue(batch, line.QuantityMilli, now, context.Operator.Id);
                    allocations.Add(new BatchAllocation(batch, line.QuantityMilli));
                }
                else
                {
                    var candidates = await BatchSupport.LoadIssueCandidatesAsync(_db, context.Branch.Id, product.Id, null, cancellationToken);
                    var allocated = BatchSupport.Allocate(candidates, line.QuantityMilli, product.Name);
                    foreach (var allocation in allocated)
                    {
                        BatchSupport.Issue(allocation.Batch, allocation.QuantityMilli, now, context.Operator.Id);
                    }

                    allocations.AddRange(allocated);
                }
            }
            else
            {
                allocations.Add(new BatchAllocation(null!, line.QuantityMilli));
            }

            var costMicro = incoming && line.UnitCostPaisa is { } explicitCost
                ? checked(explicitCost * WeightedAverageCost.MicroPaisaPerPaisa)
                : balance.AverageCostMicroPaisa;
            var movementUnitCostMicro = costMicro;
            var lineCost = incoming && line.UnitCostPaisa is { } unitCost
                ? MoneyMath.LineAmount(line.QuantityMilli, unitCost)
                : WeightedAverageCost.ValuePaisa(line.QuantityMilli, balance.AverageCostMicroPaisa);
            totalCost = checked(totalCost + lineCost);
            var balanceBefore = balance.QuantityMilli;
            var balanceAfter = incoming ? checked(balance.QuantityMilli + line.QuantityMilli) : balance.QuantityMilli - line.QuantityMilli;
            balance.AverageCostMicroPaisa = incoming
                ? WeightedAverageCost.ApplyReceipt(balance.QuantityMilli, balance.AverageCostMicroPaisa, line.QuantityMilli, lineCost)
                : WeightedAverageCost.AverageAfterIssue(balance.QuantityMilli, balance.AverageCostMicroPaisa, line.QuantityMilli);
            balance.QuantityMilli = balanceAfter;
            balance.UpdatedAtUtc = now;
            lowStockCandidates.Add((product, balance.QuantityMilli, balance.ReorderLevelMilli));

            var movementType = type switch
            {
                AdjustmentType.Increase => StockMovementType.AdjustmentIncrease,
                AdjustmentType.Damage => StockMovementType.Damage,
                AdjustmentType.Expiry => StockMovementType.Expiry,
                _ => StockMovementType.AdjustmentDecrease
            };
            var balanceCursor = balanceBefore;
            var remainingLineCost = lineCost;
            for (var allocationIndex = 0; allocationIndex < allocations.Count; allocationIndex++)
            {
                var allocation = allocations[allocationIndex];
                var isLast = allocationIndex == allocations.Count - 1;
                var allocationCost = isLast
                    ? remainingLineCost
                    : Math.Min(remainingLineCost, WeightedAverageCost.ValuePaisa(allocation.QuantityMilli, costMicro));
                remainingLineCost -= allocationCost;
                var allocationBalanceAfter = incoming
                    ? checked(balanceCursor + allocation.QuantityMilli)
                    : balanceCursor - allocation.QuantityMilli;
                balanceCursor = allocationBalanceAfter;

                var item = new StockAdjustmentItem
                {
                    StockAdjustmentId = header.Id, ProductId = product.Id, ProductBatchId = allocation.Batch?.Id,
                    QuantityMilli = allocation.QuantityMilli,
                    UnitCostMicroPaisa = costMicro, TotalCostPaisa = allocationCost, Notes = line.Notes?.Trim(),
                    CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
                };
                _db.StockAdjustmentItems.Add(item);
                createdItemCount++;
                _db.StockMovements.Add(new StockMovement
                {
                    StoreId = context.Store.Id, BranchId = context.Branch.Id, ProductId = product.Id,
                    ProductBatchId = allocation.Batch?.Id,
                    MovementType = movementType,
                    QuantityInMilli = incoming ? allocation.QuantityMilli : 0,
                    QuantityOutMilli = incoming ? 0 : allocation.QuantityMilli,
                    UnitCostMicroPaisa = movementUnitCostMicro,
                    TotalCostPaisa = allocationCost,
                    BalanceAfterMilli = allocationBalanceAfter,
                    SourceDocumentType = DocumentType.StockAdjustment,
                    SourceDocumentId = header.Id,
                    SourceDocumentNumber = documentNumber,
                    SourceLineId = item.Id,
                    OccurredAtUtc = now,
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id
                });
            }
        }

        await NotificationSupport.CreateLowStockAlertsAsync(
            _db,
            context,
            lowStockCandidates,
            now,
            cancellationToken);

        string? journalNumber = null;
        if (totalCost > 0)
        {
            journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
            var lines = type == AdjustmentType.Increase
                ? new[]
                {
                    new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.Inventory), totalCost, 0, Description: "Stock increase"),
                    new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.InventoryAdjustmentGain), 0, totalCost, Description: "Inventory adjustment gain")
                }
                : new[]
                {
                    new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.InventoryWriteOff), totalCost, 0, Description: type.ToString()),
                    new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.Inventory), 0, totalCost, Description: "Inventory write-off")
                };
            PostingSupport.AddJournal(_db, context, periodId, journalNumber, DocumentType.StockAdjustment, header.Id, documentNumber,
                $"Stock {type.ToString().ToLowerInvariant()} {documentNumber}", lines);
        }
        PostingSupport.AddAudit(_db, context, "inventory.adjustment_posted", nameof(StockAdjustment), header.Id, $"{documentNumber} ({type})");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new StockAdjustmentResultDto(header.Id, documentNumber, type.ToString(), now, createdItemCount, totalCost);
    }

    public async Task<StockCountResultDto> ReconcileCountAsync(CreateStockCountRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var description = (request.Description ?? string.Empty).Trim();
        if (description.Length is < 1 or > 512 || request.Items is null || request.Items.Count == 0
            || request.Items.Any(item => item is null || item.CountedQuantityMilli < 0 || item.Notes?.Length > 512)
            || request.Items.Select(item => (item.ProductId, item.ProductBatchId)).Distinct().Count() != request.Items.Count)
            throw AppException.Validation("stock_count_invalid", "A description and unique product/batch lines with nonnegative counted quantities are required.");

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var ids = request.Items.Select(item => item.ProductId).Distinct().ToArray();
        var products = await _db.Products.Where(product => product.StoreId == context.Store.Id && !product.IsDeleted && ids.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, cancellationToken);
        if (products.Count != ids.Length || products.Values.Any(product => !product.IsStockTracked))
            throw AppException.Validation("stock_count_products_invalid", "Select stock-tracked products from this store.");

        var now = DateTimeOffset.UtcNow;
        var countNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.StockCount, cancellationToken);
        var count = new StockCount
        {
            StoreId = context.Store.Id, BranchId = context.Branch.Id, DocumentNumber = countNumber,
            CountDateUtc = now, Description = description, Status = StockCountStatus.Posted,
            PostedAtUtc = now, PostedByUserId = context.Operator.Id,
            CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
        };
        _db.StockCounts.Add(count);
        var balances = await _db.StockBalances
            .Where(item => item.BranchId == context.Branch.Id && ids.Contains(item.ProductId))
            .ToDictionaryAsync(item => item.ProductId, cancellationToken);
        var batchIds = request.Items.Where(item => item.ProductBatchId is not null).Select(item => item.ProductBatchId!.Value).Distinct().ToList();
        var batches = batchIds.Count == 0
            ? new Dictionary<Guid, ProductBatch>()
            : await _db.ProductBatches
                .Where(item => item.BranchId == context.Branch.Id && batchIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, cancellationToken);
        var variances = new List<(StockCountLineRequest Line, Product Product, ProductBatch? Batch, StockBalance Balance, long Delta, long CostMicro, long Cost)>();
        foreach (var line in request.Items)
        {
            var product = products[line.ProductId];
            if (!balances.TryGetValue(product.Id, out var balance))
            {
                balance = new StockBalance { BranchId = context.Branch.Id, ProductId = product.Id, UpdatedAtUtc = now, RowVersion = 1 };
                _db.StockBalances.Add(balance);
                balances[product.Id] = balance;
            }

            ProductBatch? batch = null;
            if (line.ProductBatchId is { } batchId)
            {
                if (!batches.TryGetValue(batchId, out batch) || batch.ProductId != product.Id)
                {
                    throw AppException.Validation("batch_not_found", $"The selected batch for {product.Name} was not found in this branch.");
                }
            }

            if (product.IsBatchTracked && batch is null)
            {
                throw AppException.Validation("batch_selection_required", $"Select a batch for batch-tracked product {product.Name} when counting stock.");
            }

            if (!product.IsBatchTracked && batch is not null)
            {
                throw AppException.Validation("batch_not_applicable", $"{product.Name} is not batch-tracked.");
            }

            var systemQuantity = batch?.RemainingQuantityMilli ?? balance.QuantityMilli;
            var delta = checked(line.CountedQuantityMilli - systemQuantity);
            var cost = WeightedAverageCost.ValuePaisa(Math.Abs(delta), balance.AverageCostMicroPaisa);
            _db.StockCountItems.Add(new StockCountItem
            {
                StockCountId = count.Id, ProductId = product.Id, ProductBatchId = batch?.Id, SystemQuantityMilli = systemQuantity,
                CountedQuantityMilli = line.CountedQuantityMilli, VarianceQuantityMilli = delta,
                UnitCostMicroPaisa = balance.AverageCostMicroPaisa, Notes = line.Notes?.Trim(), CountedAtUtc = now,
                CountedByUserId = context.Operator.Id, CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
            });
            if (delta != 0) variances.Add((line, product, batch, balance, delta, balance.AverageCostMicroPaisa, cost));
        }

        long gain = 0;
        long loss = 0;
        var lowStockCandidates = new List<(Product Product, long QuantityMilli, long ReorderLevelMilli)>();
        if (variances.Count > 0)
        {
            var adjustmentNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.StockAdjustment, cancellationToken);
            var adjustment = new StockAdjustment
            {
                StoreId = context.Store.Id, BranchId = context.Branch.Id, DocumentNumber = adjustmentNumber,
                AdjustmentType = AdjustmentType.Correction, AdjustmentDateUtc = now, Reason = $"Physical count {countNumber}",
                Status = AdjustmentStatus.Posted, PostedAtUtc = now, PostedByUserId = context.Operator.Id,
                CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
            };
            _db.StockAdjustments.Add(adjustment);
            count.StockAdjustmentId = adjustment.Id;
            foreach (var entry in variances)
            {
                var incoming = entry.Delta > 0;
                var quantity = Math.Abs(entry.Delta);
                var balance = entry.Balance;
                balance.AverageCostMicroPaisa = incoming
                    ? WeightedAverageCost.ApplyReceipt(balance.QuantityMilli, balance.AverageCostMicroPaisa, quantity, entry.Cost)
                    : WeightedAverageCost.AverageAfterIssue(balance.QuantityMilli, balance.AverageCostMicroPaisa, quantity);
                balance.QuantityMilli = checked(balance.QuantityMilli + entry.Delta);
                balance.UpdatedAtUtc = now;
                lowStockCandidates.Add((entry.Product, balance.QuantityMilli, balance.ReorderLevelMilli));
                if (entry.Batch is not null)
                {
                    if (incoming) BatchSupport.Restore(entry.Batch, quantity, now, context.Operator.Id);
                    else BatchSupport.Issue(entry.Batch, quantity, now, context.Operator.Id);
                }

                if (incoming) gain = checked(gain + entry.Cost); else loss = checked(loss + entry.Cost);
                var adjustmentItem = new StockAdjustmentItem
                {
                    StockAdjustmentId = adjustment.Id, ProductId = entry.Product.Id, ProductBatchId = entry.Batch?.Id, QuantityMilli = quantity,
                    UnitCostMicroPaisa = entry.CostMicro, TotalCostPaisa = entry.Cost,
                    Notes = entry.Line.Notes?.Trim(), CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
                };
                _db.StockAdjustmentItems.Add(adjustmentItem);
                _db.StockMovements.Add(new StockMovement
                {
                    StoreId = context.Store.Id, BranchId = context.Branch.Id, ProductId = entry.Product.Id,
                    ProductBatchId = entry.Batch?.Id,
                    MovementType = incoming ? StockMovementType.StockCountGain : StockMovementType.StockCountLoss,
                    QuantityInMilli = incoming ? quantity : 0, QuantityOutMilli = incoming ? 0 : quantity,
                    UnitCostMicroPaisa = entry.CostMicro, TotalCostPaisa = entry.Cost,
                    BalanceAfterMilli = balance.QuantityMilli, SourceDocumentType = DocumentType.StockCount,
                    SourceDocumentId = count.Id, SourceDocumentNumber = countNumber, SourceLineId = adjustmentItem.Id,
                    OccurredAtUtc = now, CreatedAtUtc = now, CreatedByUserId = context.Operator.Id
                });
            }
            var total = checked(gain + loss);
            if (total > 0)
            {
                var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
                var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);
                var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
                var journalLines = new List<JournalDraftLine>();
                if (gain > 0)
                {
                    journalLines.Add(new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.Inventory), gain, 0, Description: "Stock count gain"));
                    journalLines.Add(new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.InventoryAdjustmentGain), 0, gain, Description: "Stock count gain"));
                }
                if (loss > 0)
                {
                    journalLines.Add(new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.InventoryWriteOff), loss, 0, Description: "Stock count loss"));
                    journalLines.Add(new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.Inventory), 0, loss, Description: "Stock count loss"));
                }
                PostingSupport.AddJournal(_db, context, periodId, journalNumber, DocumentType.StockCount, count.Id, countNumber,
                    $"Physical stock count {countNumber}", journalLines);
            }
            await NotificationSupport.CreateLowStockAlertsAsync(
                _db,
                context,
                lowStockCandidates,
                now,
                cancellationToken);
            PostingSupport.AddAudit(_db, context, "inventory.count_reconciled", nameof(StockCount), count.Id,
                $"{countNumber}: {variances.Count} variance(s), gain {gain}, loss {loss}");
        }
        else
        {
            PostingSupport.AddAudit(_db, context, "inventory.count_completed", nameof(StockCount), count.Id, $"{countNumber}: no variance");
        }
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new StockCountResultDto(count.Id, countNumber, count.Status.ToString(), request.Items.Count, variances.Count, gain, loss);
    }

    public async Task<IReadOnlyList<BranchOptionDto>> GetTransferBranchesAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        return await _db.Branches
            .Where(item => item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive)
            .OrderByDescending(item => item.IsHeadOffice)
            .ThenBy(item => item.Code)
            .Select(item => new BranchOptionDto(item.Id, item.Code, item.Name, item.IsHeadOffice))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StockTransferDto>> GetTransfersAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var headers = await _db.StockTransfers
            .Where(item => item.StoreId == context.Store.Id
                           && (item.FromBranchId == context.Branch.Id || item.ToBranchId == context.Branch.Id))
            .OrderByDescending(item => item.TransferDateUtc)
            .ThenByDescending(item => item.Id)
            .Take(200)
            .ToListAsync(cancellationToken);
        var branchIds = headers.Select(item => item.FromBranchId).Concat(headers.Select(item => item.ToBranchId)).Distinct().ToList();
        var branchNames = await _db.Branches
            .Where(item => branchIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        var transferIds = headers.Select(item => item.Id).ToList();
        var items = await _db.StockTransferItems
            .Where(item => transferIds.Contains(item.StockTransferId))
            .OrderBy(item => item.CreatedAtUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var productIds = items.Select(item => item.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Where(item => productIds.Contains(item.Id))
            .Select(item => new
            {
                item.Id,
                item.Name,
                UnitName = _db.Units.Where(unit => unit.Id == item.BaseUnitId).Select(unit => unit.Name).FirstOrDefault() ?? string.Empty
            })
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var itemsByTransfer = items.GroupBy(item => item.StockTransferId).ToDictionary(group => group.Key, group => group.ToList());
        var itemIds = items.Select(item => item.Id).ToList();
        var receivedByLine = await _db.StockMovements
            .Where(movement => movement.SourceDocumentType == DocumentType.StockTransfer
                               && movement.MovementType == StockMovementType.TransferIn
                               && movement.SourceLineId != null
                               && itemIds.Contains(movement.SourceLineId.Value))
            .GroupBy(movement => movement.SourceLineId!.Value)
            .Select(group => new { LineId = group.Key, Quantity = group.Sum(item => item.QuantityInMilli) })
            .ToDictionaryAsync(item => item.LineId, item => item.Quantity, cancellationToken);
        var batchIds = items.Where(item => item.ProductBatchId is not null).Select(item => item.ProductBatchId!.Value).Distinct().ToList();
        var batches = batchIds.Count == 0
            ? new Dictionary<Guid, ProductBatch>()
            : await _db.ProductBatches.Where(item => batchIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);

        return headers.Select(header => new StockTransferDto(
            header.Id,
            header.DocumentNumber,
            header.FromBranchId,
            branchNames.GetValueOrDefault(header.FromBranchId, string.Empty),
            header.ToBranchId,
            branchNames.GetValueOrDefault(header.ToBranchId, string.Empty),
            header.TransferDateUtc,
            header.Status.ToString(),
            header.DispatchedAtUtc,
            header.ReceivedAtUtc,
            header.Notes,
            itemsByTransfer.GetValueOrDefault(header.Id, [])
                .Select(item => new StockTransferItemDto(
                    item.Id,
                    item.ProductId,
                    products.GetValueOrDefault(item.ProductId)?.Name ?? string.Empty,
                    products.GetValueOrDefault(item.ProductId)?.UnitName ?? string.Empty,
                    item.QuantityMilli,
                    item.UnitCostMicroPaisa,
                    item.TotalCostPaisa,
                    item.Notes,
                    item.ProductBatchId,
                    item.ProductBatchId is { } batchId ? batches.GetValueOrDefault(batchId)?.BatchNumber : null,
                    item.ProductBatchId is { } expiryBatchId ? batches.GetValueOrDefault(expiryBatchId)?.ExpiryDate : null,
                    receivedByLine.GetValueOrDefault(item.Id),
                    Math.Max(0, item.QuantityMilli - receivedByLine.GetValueOrDefault(item.Id))))
                .ToList())).ToList();
    }

    public async Task<StockTransferResultDto> CreateTransferAsync(CreateStockTransferRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ToBranchId == Guid.Empty
            || request.Items is null
            || request.Items.Count == 0
            || request.Items.Any(item => item is null || item.QuantityMilli <= 0 || item.Notes?.Length > 512)
            || request.Items.Select(item => item.ProductId).Distinct().Count() != request.Items.Count
            || request.Notes?.Length > 1000)
        {
            throw AppException.Validation("stock_transfer_invalid", "Choose a destination branch and unique products with positive base-unit quantities.");
        }

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "inventory.transfer", cancellationToken);
        var fromBranchId = request.FromBranchId ?? context.Branch.Id;
        if (fromBranchId == request.ToBranchId)
        {
            throw AppException.Validation("transfer_branch_invalid", "Source and destination branches must be different.");
        }

        var branches = await _db.Branches
            .Where(item => item.StoreId == context.Store.Id && (item.Id == fromBranchId || item.Id == request.ToBranchId))
            .Where(item => !item.IsDeleted && item.IsActive)
            .ToListAsync(cancellationToken);
        if (branches.Count != 2)
        {
            throw AppException.Validation("transfer_branch_invalid", "Select active source and destination branches in this store.");
        }

        var productIds = request.Items.Select(item => item.ProductId).ToList();
        var products = await _db.Products
            .Where(item => item.StoreId == context.Store.Id && !item.IsDeleted && productIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        if (products.Count != request.Items.Count)
        {
            throw AppException.Validation("product_invalid", "One or more products were not found in this store.");
        }

        if (products.Values.Any(product => !product.IsStockTracked))
        {
            throw AppException.Validation("transfer_product_invalid", "Only stock-tracked products can be transferred.");
        }

        var now = DateTimeOffset.UtcNow;
        var documentNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.StockTransfer, cancellationToken);
        var transfer = new StockTransfer
        {
            StoreId = context.Store.Id,
            DocumentNumber = documentNumber,
            FromBranchId = fromBranchId,
            ToBranchId = request.ToBranchId,
            TransferDateUtc = now,
            Status = TransferStatus.Draft,
            Notes = Clean(request.Notes),
            CreatedAtUtc = now,
            CreatedByUserId = context.Operator.Id,
            RowVersion = 1
        };
        _db.StockTransfers.Add(transfer);
        var transferItemCount = 0;
        foreach (var line in request.Items)
        {
            var product = products[line.ProductId];
            if (!product.IsBatchTracked)
            {
                _db.StockTransferItems.Add(new StockTransferItem
                {
                    StockTransferId = transfer.Id,
                    ProductId = line.ProductId,
                    QuantityMilli = line.QuantityMilli,
                    UnitCostMicroPaisa = 0,
                    TotalCostPaisa = 0,
                    Notes = Clean(line.Notes),
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id,
                    RowVersion = 1
                });
                transferItemCount++;
                continue;
            }

            List<BatchAllocation> allocations;
            if (line.ProductBatchId is { } requestedBatchId)
            {
                var batch = await BatchSupport.FindAsync(_db, fromBranchId, product.Id, requestedBatchId, cancellationToken)
                    ?? throw AppException.Validation("batch_not_found", $"The selected batch for {product.Name} was not found at the source branch.");
                if (batch.IsActive == false || batch.RemainingQuantityMilli < line.QuantityMilli)
                {
                    throw AppException.Validation("insufficient_batch_stock", $"Batch {batch.BatchNumber} for {product.Name} does not have enough remaining stock.");
                }

                allocations = [new BatchAllocation(batch, line.QuantityMilli)];
            }
            else
            {
                var candidates = await BatchSupport.LoadIssueCandidatesAsync(_db, fromBranchId, product.Id, null, cancellationToken);
                allocations = BatchSupport.Allocate(candidates, line.QuantityMilli, product.Name);
            }

            foreach (var allocation in allocations)
            {
                _db.StockTransferItems.Add(new StockTransferItem
                {
                    StockTransferId = transfer.Id,
                    ProductId = line.ProductId,
                    ProductBatchId = allocation.Batch.Id,
                    QuantityMilli = allocation.QuantityMilli,
                    UnitCostMicroPaisa = 0,
                    TotalCostPaisa = 0,
                    Notes = Clean(line.Notes),
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id,
                    RowVersion = 1
                });
                transferItemCount++;
            }
        }

        PostingSupport.AddAudit(_db, context, "inventory.transfer.created", nameof(StockTransfer), transfer.Id, $"{documentNumber}: {transferItemCount} item(s)");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new StockTransferResultDto(transfer.Id, documentNumber, transfer.Status.ToString(), fromBranchId, request.ToBranchId, 0, null, null);
    }

    public async Task<StockTransferResultDto> DispatchTransferAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "inventory.transfer", cancellationToken);
        var transfer = await _db.StockTransfers.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.NotFound("Stock transfer was not found.");
        if (transfer.FromBranchId != context.Branch.Id)
        {
            throw AppException.Conflict("transfer_branch_mismatch", "Only the source branch can dispatch this transfer.");
        }

        if (transfer.Status != TransferStatus.Draft)
        {
            throw AppException.Conflict("transfer_not_dispatchable", "Only a draft transfer can be dispatched.");
        }

        var items = await _db.StockTransferItems
            .Where(item => item.StockTransferId == transfer.Id)
            .OrderBy(item => item.CreatedAtUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        if (items.Count == 0)
        {
            throw AppException.Conflict("transfer_empty", "The transfer has no items.");
        }

        var productIds = items.Select(item => item.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Where(item => item.StoreId == context.Store.Id && !item.IsDeleted && productIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        if (products.Count != productIds.Count || products.Values.Any(item => !item.IsStockTracked))
        {
            throw AppException.Conflict("transfer_product_invalid", "A transferred product is missing or no longer eligible for transfer.");
        }

        var balances = await _db.StockBalances
            .Where(item => item.BranchId == context.Branch.Id && productIds.Contains(item.ProductId))
            .ToDictionaryAsync(item => item.ProductId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        long totalCost = 0;
        foreach (var item in items)
        {
            if (!balances.TryGetValue(item.ProductId, out var balance) || balance.QuantityMilli < item.QuantityMilli)
            {
                var name = products[item.ProductId].Name;
                throw AppException.Validation("insufficient_stock", $"{name} does not have enough stock at the source branch for this transfer.");
            }

            ProductBatch? batch = null;
            if (item.ProductBatchId is { } batchId)
            {
                batch = await BatchSupport.FindAsync(_db, context.Branch.Id, item.ProductId, batchId, cancellationToken)
                    ?? throw AppException.Validation("batch_not_found", $"A transferred batch for {products[item.ProductId].Name} was not found at the source branch.");
                if (batch.RemainingQuantityMilli < item.QuantityMilli)
                {
                    throw AppException.Validation("insufficient_batch_stock", $"Batch {batch.BatchNumber} for {products[item.ProductId].Name} does not have enough remaining stock for this transfer.");
                }

                BatchSupport.Issue(batch, item.QuantityMilli, now, context.Operator.Id);
            }

            var unitCostMicro = balance.AverageCostMicroPaisa;
            var itemCost = WeightedAverageCost.ValuePaisa(item.QuantityMilli, unitCostMicro);
            var balanceAfter = checked(balance.QuantityMilli - item.QuantityMilli);
            balance.AverageCostMicroPaisa = WeightedAverageCost.AverageAfterIssue(
                balance.QuantityMilli,
                balance.AverageCostMicroPaisa,
                item.QuantityMilli);
            balance.QuantityMilli = balanceAfter;
            balance.UpdatedAtUtc = now;
            item.UnitCostMicroPaisa = unitCostMicro;
            item.TotalCostPaisa = itemCost;
            item.UpdatedAtUtc = now;
            item.UpdatedByUserId = context.Operator.Id;

            totalCost = checked(totalCost + itemCost);
            _db.StockMovements.Add(new StockMovement
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                ProductId = item.ProductId,
                ProductBatchId = item.ProductBatchId,
                MovementType = StockMovementType.TransferOut,
                QuantityInMilli = 0,
                QuantityOutMilli = item.QuantityMilli,
                UnitCostMicroPaisa = unitCostMicro,
                TotalCostPaisa = itemCost,
                BalanceAfterMilli = balanceAfter,
                SourceDocumentType = DocumentType.StockTransfer,
                SourceDocumentId = transfer.Id,
                SourceDocumentNumber = transfer.DocumentNumber,
                SourceLineId = item.Id,
                OccurredAtUtc = now,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });
        }

        if (totalCost > 0)
        {
            var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
            var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);
            var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
            PostingSupport.AddJournal(
                _db,
                context,
                periodId,
                journalNumber,
                DocumentType.StockTransfer,
                transfer.Id,
                transfer.DocumentNumber,
                $"Stock transfer dispatch {transfer.DocumentNumber}",
                [
                    new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.InventoryInTransit), totalCost, 0, Description: "Inventory in transit"),
                    new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.Inventory), 0, totalCost, Description: "Inventory dispatched from source")
                ]);
        }

        transfer.Status = TransferStatus.InTransit;
        transfer.DispatchedAtUtc = now;
        transfer.DispatchedByUserId = context.Operator.Id;
        transfer.UpdatedAtUtc = now;
        transfer.UpdatedByUserId = context.Operator.Id;
        PostingSupport.AddAudit(_db, context, "inventory.transfer.dispatched", nameof(StockTransfer), transfer.Id, $"{transfer.DocumentNumber}: {totalCost} paisa");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new StockTransferResultDto(transfer.Id, transfer.DocumentNumber, transfer.Status.ToString(), transfer.FromBranchId, transfer.ToBranchId, totalCost, transfer.DispatchedAtUtc, null);
    }

    public async Task<StockTransferResultDto> CancelTransferAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "inventory.transfer", cancellationToken);
        var transfer = await _db.StockTransfers.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.NotFound("Stock transfer was not found.");
        if (transfer.FromBranchId != context.Branch.Id)
        {
            throw AppException.Conflict("transfer_branch_mismatch", "Only the source branch can cancel this transfer.");
        }

        if (transfer.Status is not (TransferStatus.Draft or TransferStatus.InTransit))
        {
            throw AppException.Conflict("transfer_not_cancellable", "Only a draft or in-transit transfer can be cancelled.");
        }

        var items = await _db.StockTransferItems
            .Where(item => item.StockTransferId == transfer.Id)
            .OrderBy(item => item.CreatedAtUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        long totalCost = 0;
        if (transfer.Status == TransferStatus.InTransit)
        {
            var productIds = items.Select(item => item.ProductId).Distinct().ToList();
            var balances = await _db.StockBalances
                .Where(item => item.BranchId == transfer.FromBranchId && productIds.Contains(item.ProductId))
                .ToDictionaryAsync(item => item.ProductId, cancellationToken);
            foreach (var item in items)
            {
                if (!balances.TryGetValue(item.ProductId, out var balance))
                {
                    balance = new StockBalance
                    {
                        BranchId = transfer.FromBranchId,
                        ProductId = item.ProductId,
                        QuantityMilli = 0,
                        AverageCostMicroPaisa = 0,
                        UpdatedAtUtc = now,
                        RowVersion = 1
                    };
                    _db.StockBalances.Add(balance);
                    balances[item.ProductId] = balance;
                }

                var newAverage = WeightedAverageCost.ApplyReceipt(
                    balance.QuantityMilli,
                    balance.AverageCostMicroPaisa,
                    item.QuantityMilli,
                    item.TotalCostPaisa);
                var balanceAfter = checked(balance.QuantityMilli + item.QuantityMilli);
                balance.AverageCostMicroPaisa = newAverage;
                balance.QuantityMilli = balanceAfter;
                balance.UpdatedAtUtc = now;

                if (item.ProductBatchId is { } batchId)
                {
                    var batch = await BatchSupport.FindAsync(_db, transfer.FromBranchId, item.ProductId, batchId, cancellationToken)
                        ?? throw AppException.Conflict("batch_not_found", "A transferred batch was not found at the source branch.");
                    BatchSupport.Restore(batch, item.QuantityMilli, now, context.Operator.Id);
                }

                totalCost = checked(totalCost + item.TotalCostPaisa);
                _db.StockMovements.Add(new StockMovement
                {
                    StoreId = context.Store.Id,
                    BranchId = transfer.FromBranchId,
                    ProductId = item.ProductId,
                    ProductBatchId = item.ProductBatchId,
                    MovementType = StockMovementType.TransferCancelled,
                    QuantityInMilli = item.QuantityMilli,
                    QuantityOutMilli = 0,
                    UnitCostMicroPaisa = item.UnitCostMicroPaisa,
                    TotalCostPaisa = item.TotalCostPaisa,
                    BalanceAfterMilli = balanceAfter,
                    SourceDocumentType = DocumentType.StockTransfer,
                    SourceDocumentId = transfer.Id,
                    SourceDocumentNumber = transfer.DocumentNumber,
                    SourceLineId = item.Id,
                    OccurredAtUtc = now,
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id
                });
            }

            if (totalCost > 0)
            {
                var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
                var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);
                var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
                PostingSupport.AddJournal(
                    _db,
                    context,
                    periodId,
                    journalNumber,
                    DocumentType.StockTransfer,
                    transfer.Id,
                    transfer.DocumentNumber,
                    $"Stock transfer cancellation {transfer.DocumentNumber}",
                    [
                        new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.Inventory), totalCost, 0, Description: "Inventory restored at source"),
                        new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.InventoryInTransit), 0, totalCost, Description: "Inventory cleared from transit")
                    ]);
            }
        }

        transfer.Status = TransferStatus.Cancelled;
        transfer.UpdatedAtUtc = now;
        transfer.UpdatedByUserId = context.Operator.Id;
        PostingSupport.AddAudit(_db, context, "inventory.transfer.cancelled", nameof(StockTransfer), transfer.Id, $"{transfer.DocumentNumber}: {totalCost} paisa");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new StockTransferResultDto(transfer.Id, transfer.DocumentNumber, transfer.Status.ToString(), transfer.FromBranchId, transfer.ToBranchId, totalCost, transfer.DispatchedAtUtc, transfer.ReceivedAtUtc);
    }

    public Task<StockTransferResultDto> ReceiveTransferAsync(Guid id, CancellationToken cancellationToken = default) =>
        ReceiveTransferCoreAsync(id, null, cancellationToken);

    public Task<StockTransferResultDto> ReceiveTransferPartialAsync(
        Guid id,
        ReceiveStockTransferRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Items is null)
        {
            throw AppException.Validation("transfer_receive_invalid", "Provide receive quantities for the transfer lines.");
        }

        return ReceiveTransferCoreAsync(id, request.Items, cancellationToken);
    }

    private async Task<StockTransferResultDto> ReceiveTransferCoreAsync(
        Guid id,
        IReadOnlyList<ReceiveStockTransferLineRequest>? requestedLines,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        await PostingPermissions.RequireAsync(_db, context.Operator, "inventory.transfer", cancellationToken);
        var transfer = await _db.StockTransfers.FirstOrDefaultAsync(
            item => item.Id == id && item.StoreId == context.Store.Id,
            cancellationToken) ?? throw AppException.NotFound("Stock transfer was not found.");
        if (transfer.ToBranchId != context.Branch.Id)
        {
            throw AppException.Conflict("transfer_branch_mismatch", "Only the destination branch can receive this transfer.");
        }

        if (transfer.Status is not (TransferStatus.InTransit or TransferStatus.Partial))
        {
            throw AppException.Conflict("transfer_not_receivable", "Only an in-transit or partially received transfer can be received.");
        }

        var items = await _db.StockTransferItems
            .Where(item => item.StockTransferId == transfer.Id)
            .OrderBy(item => item.CreatedAtUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        if (items.Count == 0)
        {
            throw AppException.Conflict("transfer_empty", "The transfer has no items.");
        }

        var itemIds = items.Select(item => item.Id).ToList();
        var priorReceipts = await _db.StockMovements
            .Where(movement => movement.SourceDocumentType == DocumentType.StockTransfer
                               && movement.MovementType == StockMovementType.TransferIn
                               && movement.SourceDocumentId == transfer.Id
                               && movement.SourceLineId != null
                               && itemIds.Contains(movement.SourceLineId.Value))
            .Select(movement => new { movement.SourceLineId, movement.QuantityInMilli, movement.TotalCostPaisa })
            .ToListAsync(cancellationToken);
        var receivedByLine = priorReceipts
            .GroupBy(item => item.SourceLineId!.Value)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.QuantityInMilli));
        var receivedCostByLine = priorReceipts
            .GroupBy(item => item.SourceLineId!.Value)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.TotalCostPaisa));
        var dueByLine = items.ToDictionary(
            item => item.Id,
            item => Math.Max(0, item.QuantityMilli - receivedByLine.GetValueOrDefault(item.Id)));

        Dictionary<Guid, long> quantitiesToReceive;
        if (requestedLines is null)
        {
            quantitiesToReceive = dueByLine.Where(item => item.Value > 0).ToDictionary(item => item.Key, item => item.Value);
            if (quantitiesToReceive.Count == 0)
            {
                throw AppException.Conflict("transfer_not_receivable", "The transfer has no remaining quantity to receive.");
            }
        }
        else
        {
            if (requestedLines.Count == 0)
            {
                throw AppException.Validation("transfer_receive_invalid", "Provide at least one positive receive quantity.");
            }

            quantitiesToReceive = [];
            foreach (var requested in requestedLines)
            {
                if (!dueByLine.TryGetValue(requested.StockTransferItemId, out var due))
                {
                    throw AppException.Validation("transfer_receive_invalid", "Receive line does not belong to this transfer.");
                }

                if (quantitiesToReceive.ContainsKey(requested.StockTransferItemId))
                {
                    throw AppException.Validation("transfer_receive_invalid", "Each transfer line may appear only once in a receive request.");
                }

                if (requested.QuantityMilli < 0)
                {
                    throw AppException.Validation("transfer_receive_invalid", "Receive quantity cannot be negative.");
                }

                if (requested.QuantityMilli > due)
                {
                    throw AppException.Conflict("transfer_receive_exceeds_remaining", "Receive quantity cannot exceed the remaining transfer quantity.");
                }

                if (requested.QuantityMilli > 0)
                {
                    quantitiesToReceive[requested.StockTransferItemId] = requested.QuantityMilli;
                }
            }

            if (quantitiesToReceive.Count == 0)
            {
                throw AppException.Validation("transfer_receive_invalid", "Provide at least one positive receive quantity.");
            }
        }

        var productIds = items.Select(item => item.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Where(item => item.StoreId == context.Store.Id && productIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var balances = await _db.StockBalances
            .Where(item => item.BranchId == context.Branch.Id && productIds.Contains(item.ProductId))
            .ToDictionaryAsync(item => item.ProductId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        long totalCost = 0;
        foreach (var item in items)
        {
            if (!quantitiesToReceive.TryGetValue(item.Id, out var quantity))
            {
                continue;
            }

            var remaining = dueByLine[item.Id];
            var remainingCost = Math.Max(0, item.TotalCostPaisa - receivedCostByLine.GetValueOrDefault(item.Id));
            var receiptCost = quantity == remaining
                ? remainingCost
                : (long)(((Int128)remainingCost * quantity) / remaining);
            if (!balances.TryGetValue(item.ProductId, out var balance))
            {
                balance = new StockBalance
                {
                    BranchId = context.Branch.Id,
                    ProductId = item.ProductId,
                    QuantityMilli = 0,
                    AverageCostMicroPaisa = 0,
                    UpdatedAtUtc = now,
                    RowVersion = 1
                };
                _db.StockBalances.Add(balance);
                balances[item.ProductId] = balance;
            }

            var newAverage = WeightedAverageCost.ApplyReceipt(
                balance.QuantityMilli,
                balance.AverageCostMicroPaisa,
                quantity,
                receiptCost);
            var balanceAfter = checked(balance.QuantityMilli + quantity);
            balance.AverageCostMicroPaisa = newAverage;
            balance.QuantityMilli = balanceAfter;
            balance.UpdatedAtUtc = now;
            totalCost = checked(totalCost + receiptCost);

            Guid? destinationBatchId = null;
            if (item.ProductBatchId is { } sourceBatchId)
            {
                var sourceBatch = await _db.ProductBatches.FirstOrDefaultAsync(
                    candidate => candidate.Id == sourceBatchId
                                 && candidate.BranchId == transfer.FromBranchId
                                 && candidate.ProductId == item.ProductId,
                    cancellationToken) ?? throw AppException.Conflict("batch_not_found", "A dispatched transfer batch was not found at the source branch.");
                var product = products.GetValueOrDefault(item.ProductId)
                    ?? throw AppException.Conflict("product_invalid", "A transferred product was not found.");
                var destinationBatch = await BatchSupport.GetOrCreateForReceiptAsync(
                    _db,
                    context.Branch.Id,
                    product,
                    sourceBatch.BatchNumber,
                    sourceBatch.ManufacturingDate,
                    sourceBatch.ExpiryDate,
                    now,
                    context.Operator.Id,
                    cancellationToken);
                BatchSupport.Receive(destinationBatch, quantity, now, context.Operator.Id);
                destinationBatchId = destinationBatch.Id;
            }

            _db.StockMovements.Add(new StockMovement
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                ProductId = item.ProductId,
                ProductBatchId = destinationBatchId,
                MovementType = StockMovementType.TransferIn,
                QuantityInMilli = quantity,
                QuantityOutMilli = 0,
                UnitCostMicroPaisa = item.UnitCostMicroPaisa,
                TotalCostPaisa = receiptCost,
                BalanceAfterMilli = balanceAfter,
                SourceDocumentType = DocumentType.StockTransfer,
                SourceDocumentId = transfer.Id,
                SourceDocumentNumber = transfer.DocumentNumber,
                SourceLineId = item.Id,
                OccurredAtUtc = now,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });
        }

        if (totalCost > 0)
        {
            var periodId = await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken);
            var accounts = await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken);
            var journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
            PostingSupport.AddJournal(
                _db,
                context,
                periodId,
                journalNumber,
                DocumentType.StockTransfer,
                transfer.Id,
                transfer.DocumentNumber,
                $"Stock transfer receipt {transfer.DocumentNumber}",
                [
                    new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.Inventory), totalCost, 0, Description: "Inventory received at destination"),
                    new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.InventoryInTransit), 0, totalCost, Description: "Inventory cleared from transit")
                ]);
        }

        var complete = items.All(item => dueByLine[item.Id] - quantitiesToReceive.GetValueOrDefault(item.Id) <= 0);
        transfer.Status = complete ? TransferStatus.Received : TransferStatus.Partial;
        if (complete)
        {
            transfer.ReceivedAtUtc = now;
            transfer.ReceivedByUserId = context.Operator.Id;
        }

        transfer.UpdatedAtUtc = now;
        transfer.UpdatedByUserId = context.Operator.Id;
        PostingSupport.AddAudit(
            _db,
            context,
            complete ? "inventory.transfer.received" : "inventory.transfer.partially_received",
            nameof(StockTransfer),
            transfer.Id,
            $"{transfer.DocumentNumber}: {totalCost} paisa; status={transfer.Status}");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new StockTransferResultDto(transfer.Id, transfer.DocumentNumber, transfer.Status.ToString(), transfer.FromBranchId, transfer.ToBranchId, totalCost, transfer.DispatchedAtUtc, transfer.ReceivedAtUtc);
    }

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
