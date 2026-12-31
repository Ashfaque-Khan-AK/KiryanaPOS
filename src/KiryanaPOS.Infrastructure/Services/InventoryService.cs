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
                    select new { Movement = movement, ProductName = product.Name };
        if (productId is { } id) query = query.Where(item => item.Movement.ProductId == id);
        return await query.OrderByDescending(item => item.Movement.OccurredAtUtc).Take(200)
            .Select(item => new StockMovementDto(item.Movement.Id, item.Movement.ProductId, item.ProductName,
                item.Movement.MovementType.ToString(), item.Movement.QuantityInMilli, item.Movement.QuantityOutMilli,
                item.Movement.BalanceAfterMilli, item.Movement.TotalCostPaisa, item.Movement.OccurredAtUtc,
                item.Movement.SourceDocumentNumber))
            .ToListAsync(cancellationToken);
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
        if (products.Values.Any(product => product.IsBatchTracked || product.IsExpiryTracked))
            throw AppException.Validation("batch_tracking_not_supported", "Batch/expiry tracked products cannot be adjusted until lot allocation is enabled.");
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
            var costMicro = incoming && line.UnitCostPaisa is { } explicitCost
                ? checked(explicitCost * WeightedAverageCost.MicroPaisaPerPaisa)
                : balance.AverageCostMicroPaisa;
            var movementUnitCostMicro = costMicro;
            var lineCost = incoming && line.UnitCostPaisa is { } unitCost
                ? MoneyMath.LineAmount(line.QuantityMilli, unitCost)
                : WeightedAverageCost.ValuePaisa(line.QuantityMilli, balance.AverageCostMicroPaisa);
            totalCost = checked(totalCost + lineCost);
            var balanceAfter = incoming ? checked(balance.QuantityMilli + line.QuantityMilli) : balance.QuantityMilli - line.QuantityMilli;
            balance.AverageCostMicroPaisa = incoming
                ? WeightedAverageCost.ApplyReceipt(balance.QuantityMilli, balance.AverageCostMicroPaisa, line.QuantityMilli, lineCost)
                : WeightedAverageCost.AverageAfterIssue(balance.QuantityMilli, balance.AverageCostMicroPaisa, line.QuantityMilli);
            balance.QuantityMilli = balanceAfter;
            balance.UpdatedAtUtc = now;

            var item = new StockAdjustmentItem
            {
                StockAdjustmentId = header.Id, ProductId = product.Id, QuantityMilli = line.QuantityMilli,
                UnitCostMicroPaisa = costMicro, TotalCostPaisa = lineCost, Notes = line.Notes?.Trim(),
                CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
            };
            _db.StockAdjustmentItems.Add(item);
            _db.StockMovements.Add(new StockMovement
            {
                StoreId = context.Store.Id, BranchId = context.Branch.Id, ProductId = product.Id,
                MovementType = type switch
                {
                    AdjustmentType.Increase => StockMovementType.AdjustmentIncrease,
                    AdjustmentType.Damage => StockMovementType.Damage,
                    AdjustmentType.Expiry => StockMovementType.Expiry,
                    _ => StockMovementType.AdjustmentDecrease
                },
                QuantityInMilli = incoming ? line.QuantityMilli : 0,
                QuantityOutMilli = incoming ? 0 : line.QuantityMilli,
                UnitCostMicroPaisa = movementUnitCostMicro,
                TotalCostPaisa = lineCost,
                BalanceAfterMilli = balanceAfter,
                SourceDocumentType = DocumentType.StockAdjustment,
                SourceDocumentId = header.Id,
                SourceDocumentNumber = documentNumber,
                SourceLineId = item.Id,
                OccurredAtUtc = now,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id
            });
        }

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
        return new StockAdjustmentResultDto(header.Id, documentNumber, type.ToString(), now, request.Items.Count, totalCost);
    }

    public async Task<StockCountResultDto> ReconcileCountAsync(CreateStockCountRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var description = (request.Description ?? string.Empty).Trim();
        if (description.Length is < 1 or > 512 || request.Items is null || request.Items.Count == 0
            || request.Items.Any(item => item is null || item.CountedQuantityMilli < 0 || item.Notes?.Length > 512)
            || request.Items.Select(item => item.ProductId).Distinct().Count() != request.Items.Count)
            throw AppException.Validation("stock_count_invalid", "A description and unique products with nonnegative counted quantities are required.");

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var ids = request.Items.Select(item => item.ProductId).ToArray();
        var products = await _db.Products.Where(product => product.StoreId == context.Store.Id && !product.IsDeleted && ids.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, cancellationToken);
        if (products.Count != request.Items.Count || products.Values.Any(product => !product.IsStockTracked || product.IsBatchTracked || product.IsExpiryTracked))
            throw AppException.Validation("stock_count_products_invalid", "Select tracked products without batch or expiry tracking from this store.");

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
        var variances = new List<(StockCountLineRequest Line, Product Product, StockBalance Balance, long Delta, long CostMicro, long Cost)>();
        foreach (var line in request.Items)
        {
            var product = products[line.ProductId];
            var balance = await _db.StockBalances.FirstOrDefaultAsync(item => item.BranchId == context.Branch.Id && item.ProductId == product.Id, cancellationToken);
            if (balance is null)
            {
                balance = new StockBalance { BranchId = context.Branch.Id, ProductId = product.Id, UpdatedAtUtc = now, RowVersion = 1 };
                _db.StockBalances.Add(balance);
            }
            var delta = checked(line.CountedQuantityMilli - balance.QuantityMilli);
            var cost = WeightedAverageCost.ValuePaisa(Math.Abs(delta), balance.AverageCostMicroPaisa);
            _db.StockCountItems.Add(new StockCountItem
            {
                StockCountId = count.Id, ProductId = product.Id, SystemQuantityMilli = balance.QuantityMilli,
                CountedQuantityMilli = line.CountedQuantityMilli, VarianceQuantityMilli = delta,
                UnitCostMicroPaisa = balance.AverageCostMicroPaisa, Notes = line.Notes?.Trim(), CountedAtUtc = now,
                CountedByUserId = context.Operator.Id, CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
            });
            if (delta != 0) variances.Add((line, product, balance, delta, balance.AverageCostMicroPaisa, cost));
        }

        long gain = 0;
        long loss = 0;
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
                balance.QuantityMilli = entry.Line.CountedQuantityMilli;
                balance.UpdatedAtUtc = now;
                if (incoming) gain = checked(gain + entry.Cost); else loss = checked(loss + entry.Cost);
                var adjustmentItem = new StockAdjustmentItem
                {
                    StockAdjustmentId = adjustment.Id, ProductId = entry.Product.Id, QuantityMilli = quantity,
                    UnitCostMicroPaisa = entry.CostMicro, TotalCostPaisa = entry.Cost,
                    Notes = entry.Line.Notes?.Trim(), CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1
                };
                _db.StockAdjustmentItems.Add(adjustmentItem);
                _db.StockMovements.Add(new StockMovement
                {
                    StoreId = context.Store.Id, BranchId = context.Branch.Id, ProductId = entry.Product.Id,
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
                    item.Notes))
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

        if (products.Values.Any(product => !product.IsStockTracked || product.IsBatchTracked || product.IsExpiryTracked))
        {
            throw AppException.Validation("transfer_product_invalid", "Only stock-tracked products without batch or expiry tracking can be transferred.");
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
        foreach (var line in request.Items)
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
        }

        PostingSupport.AddAudit(_db, context, "inventory.transfer.created", nameof(StockTransfer), transfer.Id, $"{documentNumber}: {request.Items.Count} line(s)");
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
        if (products.Count != productIds.Count || products.Values.Any(item => !item.IsStockTracked || item.IsBatchTracked || item.IsExpiryTracked))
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

    public async Task<StockTransferResultDto> ReceiveTransferAsync(Guid id, CancellationToken cancellationToken = default)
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

        if (transfer.Status != TransferStatus.InTransit)
        {
            throw AppException.Conflict("transfer_not_receivable", "Only an in-transit transfer can be received.");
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
        var balances = await _db.StockBalances
            .Where(item => item.BranchId == context.Branch.Id && productIds.Contains(item.ProductId))
            .ToDictionaryAsync(item => item.ProductId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        long totalCost = 0;
        foreach (var item in items)
        {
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
                item.QuantityMilli,
                item.TotalCostPaisa);
            var balanceAfter = checked(balance.QuantityMilli + item.QuantityMilli);
            balance.AverageCostMicroPaisa = newAverage;
            balance.QuantityMilli = balanceAfter;
            balance.UpdatedAtUtc = now;
            totalCost = checked(totalCost + item.TotalCostPaisa);

            _db.StockMovements.Add(new StockMovement
            {
                StoreId = context.Store.Id,
                BranchId = context.Branch.Id,
                ProductId = item.ProductId,
                MovementType = StockMovementType.TransferIn,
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
                $"Stock transfer receipt {transfer.DocumentNumber}",
                [
                    new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.Inventory), totalCost, 0, Description: "Inventory received at destination"),
                    new JournalDraftLine(PostingSupport.RequireAccount(accounts, AccountCodes.InventoryInTransit), 0, totalCost, Description: "Inventory cleared from transit")
                ]);
        }

        transfer.Status = TransferStatus.Received;
        transfer.ReceivedAtUtc = now;
        transfer.ReceivedByUserId = context.Operator.Id;
        transfer.UpdatedAtUtc = now;
        transfer.UpdatedByUserId = context.Operator.Id;
        PostingSupport.AddAudit(_db, context, "inventory.transfer.received", nameof(StockTransfer), transfer.Id, $"{transfer.DocumentNumber}: {totalCost} paisa");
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
