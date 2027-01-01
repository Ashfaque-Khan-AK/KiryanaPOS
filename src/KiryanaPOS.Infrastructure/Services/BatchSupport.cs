using KiryanaPOS.Application.Common;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Inventory;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

/// <summary>
/// Shared batch/lot policy for tracked products. StockBalances remain the product-level
/// weighted-average projection; ProductBatch rows track the physical lot quantities.
/// </summary>
internal static class BatchSupport
{
    public static async Task<ProductBatch?> FindAsync(
        KiryanaDbContext db,
        Guid branchId,
        Guid productId,
        Guid batchId,
        CancellationToken cancellationToken)
    {
        var local = db.ProductBatches.Local.FirstOrDefault(item => item.Id == batchId && item.BranchId == branchId && item.ProductId == productId);
        if (local is not null)
        {
            return local;
        }

        return await db.ProductBatches.FirstOrDefaultAsync(
            item => item.Id == batchId && item.BranchId == branchId && item.ProductId == productId,
            cancellationToken);
    }

    public static async Task<ProductBatch> GetOrCreateForReceiptAsync(
        KiryanaDbContext db,
        Guid branchId,
        Product product,
        string? batchNumber,
        DateOnly? manufacturingDate,
        DateOnly? expiryDate,
        DateTimeOffset now,
        Guid? userId,
        CancellationToken cancellationToken)
    {
        if (!product.IsBatchTracked)
        {
            throw AppException.Validation("batch_tracking_not_enabled", $"{product.Name} is not batch-tracked.");
        }

        var number = (batchNumber ?? string.Empty).Trim();
        if (number.Length is < 1 or > 64)
        {
            throw AppException.Validation("batch_number_required", $"A batch number (up to 64 characters) is required for {product.Name}.");
        }

        if (product.IsExpiryTracked && expiryDate is null)
        {
            throw AppException.Validation("expiry_date_required", $"An expiry date is required for {product.Name}.");
        }

        if (manufacturingDate is not null && expiryDate is not null && expiryDate < manufacturingDate)
        {
            throw AppException.Validation("expiry_date_invalid", "Expiry date cannot be before the manufacturing date.");
        }

        var batch = db.ProductBatches.Local.FirstOrDefault(
            item => item.BranchId == branchId && item.ProductId == product.Id && string.Equals(item.BatchNumber, number, StringComparison.OrdinalIgnoreCase));
        batch ??= await db.ProductBatches.FirstOrDefaultAsync(
            item => item.BranchId == branchId && item.ProductId == product.Id && item.BatchNumber.ToUpper() == number.ToUpper(),
            cancellationToken);

        if (batch is null)
        {
            batch = new ProductBatch
            {
                BranchId = branchId,
                ProductId = product.Id,
                BatchNumber = number,
                ManufacturingDate = manufacturingDate,
                ExpiryDate = expiryDate,
                ReceivedQuantityMilli = 0,
                RemainingQuantityMilli = 0,
                IsActive = true,
                CreatedAtUtc = now,
                CreatedByUserId = userId,
                RowVersion = 1
            };
            db.ProductBatches.Add(batch);
            return batch;
        }

        if (batch.ManufacturingDate is not null && manufacturingDate is not null && batch.ManufacturingDate != manufacturingDate)
        {
            throw AppException.Validation("batch_details_conflict", $"Batch {number} already exists with a different manufacturing date.");
        }

        if (batch.ExpiryDate is not null && expiryDate is not null && batch.ExpiryDate != expiryDate)
        {
            throw AppException.Validation("batch_details_conflict", $"Batch {number} already exists with a different expiry date.");
        }

        if (product.IsExpiryTracked && batch.ExpiryDate is null)
        {
            if (expiryDate is null)
            {
                throw AppException.Validation("expiry_date_required", $"An expiry date is required for {product.Name}.");
            }

            batch.ExpiryDate = expiryDate;
        }

        batch.ManufacturingDate ??= manufacturingDate;
        batch.IsActive = true;
        batch.UpdatedAtUtc = now;
        batch.UpdatedByUserId = userId;
        return batch;
    }

    public static void Receive(ProductBatch batch, long quantityMilli, DateTimeOffset now, Guid? userId)
    {
        if (quantityMilli <= 0)
        {
            throw AppException.Validation("quantity_invalid", "Batch receipt quantity must be positive.");
        }

        batch.ReceivedQuantityMilli = checked(batch.ReceivedQuantityMilli + quantityMilli);
        batch.RemainingQuantityMilli = checked(batch.RemainingQuantityMilli + quantityMilli);
        batch.IsActive = true;
        batch.UpdatedAtUtc = now;
        batch.UpdatedByUserId = userId;
    }

    public static void Restore(ProductBatch batch, long quantityMilli, DateTimeOffset now, Guid? userId)
    {
        if (quantityMilli <= 0)
        {
            throw AppException.Validation("quantity_invalid", "Batch restore quantity must be positive.");
        }

        batch.RemainingQuantityMilli = checked(batch.RemainingQuantityMilli + quantityMilli);
        batch.IsActive = true;
        batch.UpdatedAtUtc = now;
        batch.UpdatedByUserId = userId;
    }

    public static void Issue(ProductBatch batch, long quantityMilli, DateTimeOffset now, Guid? userId)
    {
        if (quantityMilli <= 0)
        {
            throw AppException.Validation("quantity_invalid", "Batch issue quantity must be positive.");
        }

        if (batch.RemainingQuantityMilli < quantityMilli)
        {
            throw AppException.Validation("insufficient_batch_stock", $"Batch {batch.BatchNumber} does not have enough remaining stock.");
        }

        batch.RemainingQuantityMilli = checked(batch.RemainingQuantityMilli - quantityMilli);
        batch.UpdatedAtUtc = now;
        batch.UpdatedByUserId = userId;
    }

    public static async Task<List<ProductBatch>> LoadIssueCandidatesAsync(
        KiryanaDbContext db,
        Guid branchId,
        Guid productId,
        DateOnly? minimumExpiryDate,
        CancellationToken cancellationToken)
    {
        var query = db.ProductBatches
            .Where(item => item.BranchId == branchId
                           && item.ProductId == productId
                           && item.IsActive
                           && item.RemainingQuantityMilli > 0);
        if (minimumExpiryDate is { } minimum)
        {
            query = query.Where(item => item.ExpiryDate == null || item.ExpiryDate >= minimum);
        }

        return await query
            .OrderBy(item => item.ExpiryDate == null)
            .ThenBy(item => item.ExpiryDate)
            .ThenBy(item => item.CreatedAtUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Allocates a quantity across FEFO-ordered candidates without mutating them.</summary>
    public static List<BatchAllocation> Allocate(
        IReadOnlyList<ProductBatch> candidates,
        long quantityMilli,
        string productName,
        Dictionary<Guid, long>? simulatedRemaining = null)
    {
        if (quantityMilli <= 0)
        {
            throw AppException.Validation("quantity_invalid", "Quantity must be positive.");
        }

        var allocations = new List<BatchAllocation>();
        var remaining = quantityMilli;
        foreach (var batch in candidates)
        {
            if (remaining == 0)
            {
                break;
            }

            var available = simulatedRemaining is null
                ? batch.RemainingQuantityMilli
                : simulatedRemaining.GetValueOrDefault(batch.Id);
            if (available <= 0)
            {
                continue;
            }

            var take = Math.Min(available, remaining);
            allocations.Add(new BatchAllocation(batch, take));
            remaining -= take;
        }

        if (remaining > 0)
        {
            throw AppException.Validation(
                "insufficient_batch_stock",
                $"{productName} does not have enough unexpired batch stock. Short by {remaining} milli-units.");
        }

        return allocations;
    }
}

internal sealed record BatchAllocation(ProductBatch Batch, long QuantityMilli);
