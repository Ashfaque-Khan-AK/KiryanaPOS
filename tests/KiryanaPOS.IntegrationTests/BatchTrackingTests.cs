using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class BatchTrackingTests
{
    [Fact]
    public async Task Batch_and_expiry_tracking_supports_fefo_sales_returns_adjustments_counts_transfers_and_expiry_reports()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var unit = bootstrap.Units.Single(item => item.Code == "PC");
        var cash = bootstrap.PaymentMethods.Single(item => item.Code == "CASH");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var mainBranchId = bootstrap.Store.BranchId;

        var supplier = await host.PartyAsync(service => service.SaveSupplierAsync(
            new SavePartyRequest(null, null, "Batch Supplier", null, null, 5_000_000, true)));
        var productResult = await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            null,
            "BATCH-1",
            "Batch Product",
            bootstrap.Categories.FirstOrDefault()?.Id,
            unit.Id,
            30_000,
            0,
            0,
            true,
            2_000,
            1_000,
            null,
            null,
            true,
            true,
            "OPEN-1",
            null,
            today.AddDays(10))));
        var productId = productResult.Id;

        var purchaseSoon = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "BATCH-INV-SOON",
            [new PurchaseLineRequest(productId, null, 2_000, 1_400, 0, "SOON", today.AddDays(5))],
            0,
            [],
            null)));
        var purchaseLate = await host.PurchasingAsync(service => service.CreatePurchaseAsync(new CreatePurchaseRequest(
            supplier.Id,
            "BATCH-INV-LATE",
            [new PurchaseLineRequest(productId, null, 3_000, 1_500, 0, "LATE", today.AddDays(30))],
            0,
            [],
            null)));
        var purchaseSoonLine = purchaseSoon.Items.Single();
        var purchaseLateLine = purchaseLate.Items.Single();

        var batchesBeforeSale = await host.InventoryAsync(service => service.GetBatchesAsync(productId, true));
        Assert.Equal(3, batchesBeforeSale.Count);
        Assert.Equal(2_000, batchesBeforeSale.Single(item => item.BatchNumber == "OPEN-1").RemainingQuantityMilli);
        Assert.Equal(2_000, batchesBeforeSale.Single(item => item.BatchNumber == "SOON").RemainingQuantityMilli);
        Assert.Equal(3_000, batchesBeforeSale.Single(item => item.BatchNumber == "LATE").RemainingQuantityMilli);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(productId, null, 4_000, null, 0)],
            0,
            [new TenderRequest(cash.Id, 120_000, null, null)],
            null)));
        var saleLine = sale.Items.Single();
        Assert.Null(saleLine.ProductBatchId);

        await using (var db = host.CreateContext())
        {
            var saleMovements = await db.StockMovements
                .Where(item => item.SourceDocumentType == Domain.Common.DocumentType.Sale && item.SourceDocumentId == sale.Id)
                .OrderBy(item => item.CreatedAtUtc).ThenBy(item => item.Id)
                .ToListAsync();
            Assert.Equal(2, saleMovements.Count);
            var soonBatch = await db.ProductBatches.SingleAsync(item => item.ProductId == productId && item.BatchNumber == "SOON");
            var openingBatch = await db.ProductBatches.SingleAsync(item => item.ProductId == productId && item.BatchNumber == "OPEN-1");
            var lateBatch = await db.ProductBatches.SingleAsync(item => item.ProductId == productId && item.BatchNumber == "LATE");
            Assert.Equal(0, soonBatch.RemainingQuantityMilli);
            Assert.Equal(0, openingBatch.RemainingQuantityMilli);
            Assert.Equal(3_000, lateBatch.RemainingQuantityMilli);
            Assert.Contains(saleMovements, movement => movement.ProductBatchId == soonBatch.Id && movement.QuantityOutMilli == 2_000);
            Assert.Contains(saleMovements, movement => movement.ProductBatchId == openingBatch.Id && movement.QuantityOutMilli == 2_000);
        }

        var firstReturn = await host.SalesAsync(service => service.CreateSaleReturnAsync(new CreateSaleReturnRequest(
            sale.Id,
            [new SaleReturnLineRequest(saleLine.Id, 1_000, true)],
            "Partial batch return",
            cash.Id,
            null,
            null)));
        Assert.Equal(30_000, firstReturn.GrandTotalPaisa);

        var secondReturn = await host.SalesAsync(service => service.CreateSaleReturnAsync(new CreateSaleReturnRequest(
            sale.Id,
            [new SaleReturnLineRequest(saleLine.Id, 1_500, true)],
            "Cross-batch return",
            cash.Id,
            null,
            null)));
        Assert.Equal(45_000, secondReturn.GrandTotalPaisa);

        var afterReturns = await host.InventoryAsync(service => service.GetBatchesAsync(productId, true));
        Assert.Equal(2_000, afterReturns.Single(item => item.BatchNumber == "SOON").RemainingQuantityMilli);
        Assert.Equal(500, afterReturns.Single(item => item.BatchNumber == "OPEN-1").RemainingQuantityMilli);
        Assert.Equal(3_000, afterReturns.Single(item => item.BatchNumber == "LATE").RemainingQuantityMilli);

        var purchaseReturn = await host.PurchasingAsync(service => service.CreatePurchaseReturnAsync(new CreatePurchaseReturnRequest(
            purchaseSoon.Id,
            [new PurchaseReturnLineRequest(purchaseSoonLine.Id, 500)],
            "Return part of SOON batch",
            null)));
        Assert.Equal(0, purchaseReturn.RefundReceivedPaisa);
        Assert.Equal(1_500, (await host.InventoryAsync(service => service.GetBatchesAsync(productId, true)))
            .Single(item => item.BatchNumber == "SOON").RemainingQuantityMilli);

        await host.PurchasingAsync(service => service.ReversePurchaseReturnAsync(
            purchaseReturn.Id,
            new ReversePurchaseReturnRequest("Return cancelled")));
        Assert.Equal(2_000, (await host.InventoryAsync(service => service.GetBatchesAsync(productId, true)))
            .Single(item => item.BatchNumber == "SOON").RemainingQuantityMilli);

        var openingBatchId = (await host.InventoryAsync(service => service.GetBatchesAsync(productId, true)))
            .Single(item => item.BatchNumber == "OPEN-1").Id;
        await host.InventoryAsync(service => service.CreateAdjustmentAsync(new CreateStockAdjustmentRequest(
            "Damage",
            "Damaged opening batch units",
            [new StockAdjustmentLineRequest(productId, 200, null, "damage", openingBatchId)])));
        Assert.Equal(300, (await host.InventoryAsync(service => service.GetBatchesAsync(productId, true)))
            .Single(item => item.BatchNumber == "OPEN-1").RemainingQuantityMilli);

        await host.InventoryAsync(service => service.CreateAdjustmentAsync(new CreateStockAdjustmentRequest(
            "Increase",
            "New adjustment batch",
            [new StockAdjustmentLineRequest(productId, 1_000, 1_200, "new stock", null, "ADJ-1", null, today.AddDays(20))])));
        Assert.Equal(1_000, (await host.InventoryAsync(service => service.GetBatchesAsync(productId, true)))
            .Single(item => item.BatchNumber == "ADJ-1").RemainingQuantityMilli);

        var lateBatchId = (await host.InventoryAsync(service => service.GetBatchesAsync(productId, true)))
            .Single(item => item.BatchNumber == "LATE").Id;
        var count = await host.InventoryAsync(service => service.ReconcileCountAsync(new CreateStockCountRequest(
            "Batch physical count",
            [new StockCountLineRequest(productId, 2_800, "counted", lateBatchId)])));
        Assert.Equal(1, count.VarianceCount);
        Assert.Equal(2_800, (await host.InventoryAsync(service => service.GetBatchesAsync(productId, true)))
            .Single(item => item.BatchNumber == "LATE").RemainingQuantityMilli);

        var expiring = await host.InventoryAsync(service => service.GetBatchReportAsync(7));
        Assert.Contains(expiring.ExpiringBatches, item => item.BatchNumber == "SOON");
        Assert.DoesNotContain(expiring.ExpiringBatches, item => item.BatchNumber == "LATE");

        Guid destinationBranchId;
        await using (var db = host.CreateContext())
        {
            var storeId = await db.Stores.Select(item => item.Id).SingleAsync();
            var destination = new Branch
            {
                StoreId = storeId,
                Code = "BATCH-BR2",
                Name = "Batch Branch",
                IsHeadOffice = false,
                IsActive = true
            };
            db.Branches.Add(destination);
            await db.SaveChangesAsync();
            destinationBranchId = destination.Id;
        }

        var transfer = await host.InventoryAsync(service => service.CreateTransferAsync(
            new CreateStockTransferRequest(destinationBranchId, [new StockTransferLineRequest(productId, 1_000)], "Batch transfer")));
        await host.InventoryAsync(service => service.DispatchTransferAsync(transfer.Id));

        await using (var db = host.CreateContext())
        {
            var owner = await db.Users.SingleAsync(item => item.UserName == "owner");
            owner.HomeBranchId = destinationBranchId;
            await db.SaveChangesAsync();
        }

        await host.InventoryAsync(service => service.ReceiveTransferAsync(transfer.Id));

        await using (var db = host.CreateContext())
        {
            var sourceBatch = await db.ProductBatches.SingleAsync(item => item.BranchId == mainBranchId && item.ProductId == productId && item.BatchNumber == "SOON");
            var destinationBatch = await db.ProductBatches.SingleAsync(item => item.BranchId == destinationBranchId && item.ProductId == productId && item.BatchNumber == "SOON");
            Assert.Equal(1_000, sourceBatch.RemainingQuantityMilli);
            Assert.Equal(1_000, destinationBatch.RemainingQuantityMilli);
            var batchMovements = await db.StockMovements.Where(item => item.SourceDocumentId == transfer.Id).ToListAsync();
            Assert.Contains(batchMovements, item => item.MovementType == Domain.Common.StockMovementType.TransferOut && item.ProductBatchId == sourceBatch.Id);
            Assert.Contains(batchMovements, item => item.MovementType == Domain.Common.StockMovementType.TransferIn && item.ProductBatchId == destinationBatch.Id);
        }
    }
}
