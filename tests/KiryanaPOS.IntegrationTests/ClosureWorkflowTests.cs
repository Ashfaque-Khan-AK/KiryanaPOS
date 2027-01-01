using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class ClosureWorkflowTests
{
    [Fact]
    public async Task In_transit_transfer_cancel_restores_source_balance_cost_batch_and_accounts()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var mainBranchId = bootstrap.Store.BranchId;
        var unit = bootstrap.Units.Single(item => item.Code == "PC");
        var product = await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            null,
            "CANCEL-BATCH",
            "Cancellable batch product",
            bootstrap.Categories.FirstOrDefault()?.Id,
            unit.Id,
            15_000,
            0,
            0,
            true,
            10_000,
            10_000,
            IsBatchTracked: true,
            OpeningBatchNumber: "CANCEL-BATCH-1")));
        Guid destinationBranchId;
        Guid sourceBatchId;
        await using (var db = host.CreateContext())
        {
            var storeId = await db.Stores.Select(item => item.Id).SingleAsync();
            var destination = new Branch
            {
                StoreId = storeId,
                Code = "BR-CANCEL",
                Name = "Cancellation Branch",
                IsHeadOffice = false,
                IsActive = true
            };
            db.Branches.Add(destination);
            await db.SaveChangesAsync();
            destinationBranchId = destination.Id;
            sourceBatchId = await db.ProductBatches
                .Where(item => item.ProductId == product.Id && item.BranchId == mainBranchId && item.BatchNumber == "CANCEL-BATCH-1")
                .Select(item => item.Id)
                .SingleAsync();
        }

        var draft = await host.InventoryAsync(service => service.CreateTransferAsync(new CreateStockTransferRequest(
            destinationBranchId,
            [new StockTransferLineRequest(product.Id, 6_000, ProductBatchId: sourceBatchId)],
            "Batch transfer to cancel")));
        var dispatched = await host.InventoryAsync(service => service.DispatchTransferAsync(draft.Id));
        Assert.Equal("InTransit", dispatched.Status);
        Assert.Equal(60_000, dispatched.TotalCostPaisa);

        await using (var db = host.CreateContext())
        {
            Assert.Equal(4_000, (await db.StockBalances.SingleAsync(item => item.BranchId == mainBranchId && item.ProductId == product.Id)).QuantityMilli);
            var batch = await db.ProductBatches.SingleAsync(item => item.Id == sourceBatchId);
            Assert.Equal(4_000, batch.RemainingQuantityMilli);
            Assert.Equal(10_000, batch.ReceivedQuantityMilli);
            Assert.Equal(60_000, await AccountBalanceAsync(db, "1210"));
            Assert.Equal(40_000, await AccountBalanceAsync(db, "1200"));

            var owner = await db.Users.SingleAsync(item => item.UserName == "owner");
            owner.HomeBranchId = destinationBranchId;
            await db.SaveChangesAsync();
        }

        var wrongBranch = await Assert.ThrowsAsync<AppException>(() => host.InventoryAsync(service =>
            service.CancelTransferAsync(draft.Id)));
        Assert.Equal("transfer_branch_mismatch", wrongBranch.Code);

        await using (var db = host.CreateContext())
        {
            var owner = await db.Users.SingleAsync(item => item.UserName == "owner");
            owner.HomeBranchId = mainBranchId;
            await db.SaveChangesAsync();
        }

        var cancelled = await host.InventoryAsync(service => service.CancelTransferAsync(draft.Id));
        Assert.Equal("Cancelled", cancelled.Status);
        Assert.Equal(60_000, cancelled.TotalCostPaisa);
        await using (var db = host.CreateContext())
        {
            var balance = await db.StockBalances.SingleAsync(item => item.BranchId == mainBranchId && item.ProductId == product.Id);
            Assert.Equal(10_000, balance.QuantityMilli);
            Assert.Equal(10_000 * WeightedAverageCost.MicroPaisaPerPaisa, balance.AverageCostMicroPaisa);
            var batch = await db.ProductBatches.SingleAsync(item => item.Id == sourceBatchId);
            Assert.Equal(10_000, batch.RemainingQuantityMilli);
            Assert.Equal(10_000, batch.ReceivedQuantityMilli);
            Assert.False(await db.StockBalances.AnyAsync(item => item.BranchId == destinationBranchId && item.ProductId == product.Id));
            Assert.Equal(0, await AccountBalanceAsync(db, "1210"));
            Assert.Equal(100_000, await AccountBalanceAsync(db, "1200"));
            Assert.Equal(2, await db.JournalEntries.CountAsync(item => item.SourceDocumentType == DocumentType.StockTransfer));
            var restoreMovement = await db.StockMovements.SingleAsync(item =>
                item.SourceDocumentId == draft.Id && item.MovementType == StockMovementType.TransferCancelled);
            Assert.Equal(6_000, restoreMovement.QuantityInMilli);
            Assert.Equal(0, restoreMovement.QuantityOutMilli);
            Assert.Equal(10_000, restoreMovement.BalanceAfterMilli);
            Assert.Equal(sourceBatchId, restoreMovement.ProductBatchId);
            Assert.True(await db.AuditLogs.AnyAsync(item =>
                item.Action == "inventory.transfer.cancelled" && item.EntityId == draft.Id.ToString()));
            await AssertJournalIntegrityAsync(db);
        }

        var replay = await Assert.ThrowsAsync<AppException>(() => host.InventoryAsync(service =>
            service.CancelTransferAsync(draft.Id)));
        Assert.Equal("transfer_not_cancellable", replay.Code);

        var draftToCancel = await host.InventoryAsync(service => service.CreateTransferAsync(new CreateStockTransferRequest(
            destinationBranchId,
            [new StockTransferLineRequest(product.Id, 1_000)],
            "Draft-only cancellation")));
        var draftCancelled = await host.InventoryAsync(service => service.CancelTransferAsync(draftToCancel.Id));
        Assert.Equal("Cancelled", draftCancelled.Status);
        Assert.Equal(0, draftCancelled.TotalCostPaisa);
        await using (var db = host.CreateContext())
        {
            Assert.Equal(10_000, (await db.StockBalances.SingleAsync(item => item.BranchId == mainBranchId && item.ProductId == product.Id)).QuantityMilli);
            Assert.False(await db.StockMovements.AnyAsync(item => item.SourceDocumentId == draftToCancel.Id));
        }
    }

    [Fact]
    public async Task Partial_transfer_receipt_updates_batches_cost_journals_and_allows_final_receipt()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var mainBranchId = bootstrap.Store.BranchId;
        var unit = bootstrap.Units.Single(item => item.Code == "PC");
        var product = await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            null,
            "PARTIAL-BATCH",
            "Partial batch product",
            bootstrap.Categories.FirstOrDefault()?.Id,
            unit.Id,
            15_000,
            0,
            0,
            true,
            10_000,
            10_000,
            IsBatchTracked: true,
            OpeningBatchNumber: "PARTIAL-BATCH-1")));
        Guid destinationBranchId;
        Guid sourceBatchId;
        await using (var db = host.CreateContext())
        {
            var storeId = await db.Stores.Select(item => item.Id).SingleAsync();
            var destination = new Branch
            {
                StoreId = storeId,
                Code = "BR-PARTIAL",
                Name = "Partial Branch",
                IsHeadOffice = false,
                IsActive = true
            };
            db.Branches.Add(destination);
            await db.SaveChangesAsync();
            destinationBranchId = destination.Id;
            sourceBatchId = await db.ProductBatches
                .Where(item => item.ProductId == product.Id && item.BranchId == mainBranchId && item.BatchNumber == "PARTIAL-BATCH-1")
                .Select(item => item.Id)
                .SingleAsync();
        }

        var draft = await host.InventoryAsync(service => service.CreateTransferAsync(new CreateStockTransferRequest(
            destinationBranchId,
            [new StockTransferLineRequest(product.Id, 6_000, ProductBatchId: sourceBatchId)],
            "Partial receipt transfer")));
        await host.InventoryAsync(service => service.DispatchTransferAsync(draft.Id));
        await using (var db = host.CreateContext())
        {
            var owner = await db.Users.SingleAsync(item => item.UserName == "owner");
            owner.HomeBranchId = destinationBranchId;
            await db.SaveChangesAsync();
        }

        var itemId = (await host.InventoryAsync(service => service.GetTransfersAsync()))
            .Single(item => item.Id == draft.Id).Items.Single().Id;
        var exceeds = await Assert.ThrowsAsync<AppException>(() => host.InventoryAsync(service =>
            service.ReceiveTransferPartialAsync(draft.Id, new ReceiveStockTransferRequest(
                [new ReceiveStockTransferLineRequest(itemId, 6_001)]))));
        Assert.Equal("transfer_receive_exceeds_remaining", exceeds.Code);

        var partial = await host.InventoryAsync(service =>
            service.ReceiveTransferPartialAsync(draft.Id, new ReceiveStockTransferRequest(
                [new ReceiveStockTransferLineRequest(itemId, 2_500)])));
        Assert.Equal("Partial", partial.Status);
        Assert.Equal(25_000, partial.TotalCostPaisa);
        Assert.Null(partial.ReceivedAtUtc);
        var listedPartial = (await host.InventoryAsync(service => service.GetTransfersAsync())).Single(item => item.Id == draft.Id);
        Assert.Equal("Partial", listedPartial.Status);
        Assert.Equal(2_500, listedPartial.Items.Single().ReceivedQuantityMilli);
        Assert.Equal(3_500, listedPartial.Items.Single().RemainingQuantityMilli);
        await using (var db = host.CreateContext())
        {
            var owner = await db.Users.SingleAsync(item => item.UserName == "owner");
            owner.HomeBranchId = mainBranchId;
            await db.SaveChangesAsync();
        }

        var cancelBlocked = await Assert.ThrowsAsync<AppException>(() => host.InventoryAsync(service =>
            service.CancelTransferAsync(draft.Id)));
        Assert.Equal("transfer_not_cancellable", cancelBlocked.Code);
        await using (var db = host.CreateContext())
        {
            var owner = await db.Users.SingleAsync(item => item.UserName == "owner");
            owner.HomeBranchId = destinationBranchId;
            await db.SaveChangesAsync();
        }
        await using (var db = host.CreateContext())
        {
            var destinationBalance = await db.StockBalances.SingleAsync(item => item.BranchId == destinationBranchId && item.ProductId == product.Id);
            Assert.Equal(2_500, destinationBalance.QuantityMilli);
            Assert.Equal(10_000 * WeightedAverageCost.MicroPaisaPerPaisa, destinationBalance.AverageCostMicroPaisa);
            var destinationBatch = await db.ProductBatches.SingleAsync(item => item.BranchId == destinationBranchId && item.ProductId == product.Id && item.BatchNumber == "PARTIAL-BATCH-1");
            Assert.Equal(2_500, destinationBatch.RemainingQuantityMilli);
            Assert.Equal(2_500, destinationBatch.ReceivedQuantityMilli);
            var sourceBatch = await db.ProductBatches.SingleAsync(item => item.Id == sourceBatchId);
            Assert.Equal(4_000, sourceBatch.RemainingQuantityMilli);
            Assert.Equal(10_000, sourceBatch.ReceivedQuantityMilli);
            Assert.Equal(35_000, await AccountBalanceAsync(db, "1210"));
            Assert.Equal(65_000, await AccountBalanceAsync(db, "1200"));
            Assert.True(await db.AuditLogs.AnyAsync(item => item.Action == "inventory.transfer.partially_received" && item.EntityId == draft.Id.ToString()));
        }

        var finalReceipt = await host.InventoryAsync(service => service.ReceiveTransferAsync(draft.Id));
        Assert.Equal("Received", finalReceipt.Status);
        Assert.Equal(35_000, finalReceipt.TotalCostPaisa);
        Assert.NotNull(finalReceipt.ReceivedAtUtc);
        await using (var db = host.CreateContext())
        {
            var destinationBalance = await db.StockBalances.SingleAsync(item => item.BranchId == destinationBranchId && item.ProductId == product.Id);
            Assert.Equal(6_000, destinationBalance.QuantityMilli);
            Assert.Equal(10_000 * WeightedAverageCost.MicroPaisaPerPaisa, destinationBalance.AverageCostMicroPaisa);
            var destinationBatch = await db.ProductBatches.SingleAsync(item => item.BranchId == destinationBranchId && item.ProductId == product.Id && item.BatchNumber == "PARTIAL-BATCH-1");
            Assert.Equal(6_000, destinationBatch.RemainingQuantityMilli);
            Assert.Equal(6_000, destinationBatch.ReceivedQuantityMilli);
            Assert.Equal(0, await AccountBalanceAsync(db, "1210"));
            Assert.Equal(100_000, await AccountBalanceAsync(db, "1200"));
            var receipts = await db.StockMovements
                .Where(item => item.SourceDocumentId == draft.Id && item.MovementType == StockMovementType.TransferIn)
                .OrderBy(item => item.QuantityInMilli)
                .ToListAsync();
            Assert.Equal(2, receipts.Count);
            Assert.Equal(2_500, receipts[0].QuantityInMilli);
            Assert.Equal(25_000, receipts[0].TotalCostPaisa);
            Assert.Equal(3_500, receipts[1].QuantityInMilli);
            Assert.Equal(35_000, receipts[1].TotalCostPaisa);
            Assert.Equal(3, await db.JournalEntries.CountAsync(item => item.SourceDocumentType == DocumentType.StockTransfer));
            Assert.True(await db.AuditLogs.AnyAsync(item => item.Action == "inventory.transfer.received" && item.EntityId == draft.Id.ToString()));
            await AssertJournalIntegrityAsync(db);
        }
    }

    [Fact]
    public async Task Product_translations_and_effective_dated_price_types_round_trip_and_keep_history()

    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var unit = bootstrap.Units.Single(item => item.Code == "PC");
        var product = await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            null,
            "TRANSLATED-1",
            "Tea Pack",
            bootstrap.Categories.FirstOrDefault()?.Id,
            unit.Id,
            15_000,
            0,
            0,
            true,
            Translations:
            [
                new SaveProductTranslationRequest("ur", "چائے پیک", Keywords: "چائے"),
                new SaveProductTranslationRequest("sd", "چانه پيڪ")
            ])));

        var created = (await host.CatalogAsync(service => service.GetProductsAsync())).Single(item => item.Id == product.Id);
        Assert.Equal(2, created.Translations!.Count);
        Assert.Contains(created.Translations!, item => item.LanguageCode == "ur" && item.Name == "چائے پیک" && item.Keywords == "چائے");
        Assert.Contains(created.Translations!, item => item.LanguageCode == "sd" && item.Name == "چانه پيڪ");

        var invalidLanguage = await Assert.ThrowsAsync<AppException>(() => host.CatalogAsync(service =>
            service.SaveProductAsync(new SaveProductRequest(
                null,
                "TRANSLATED-BAD",
                "Bad translation",
                bootstrap.Categories.FirstOrDefault()?.Id,
                unit.Id,
                1_000,
                0,
                0,
                true,
                Translations: [new SaveProductTranslationRequest("xx", "Unknown language")]))));
        Assert.Equal("product_translation_language_invalid", invalidLanguage.Code);

        await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            product.Id,
            "TRANSLATED-1",
            "Tea Pack",
            bootstrap.Categories.FirstOrDefault()?.Id,
            unit.Id,
            15_000,
            0,
            0,
            true,
            Translations:
            [
                new SaveProductTranslationRequest("ur", "چائے کا پیکٹ"),
                new SaveProductTranslationRequest("sd", string.Empty)
            ])));
        var updated = (await host.CatalogAsync(service => service.GetProductsAsync())).Single(item => item.Id == product.Id);
        var onlyTranslation = Assert.Single(updated.Translations!);
        Assert.Equal("ur", onlyTranslation.LanguageCode);
        Assert.Equal("چائے کا پیکٹ", onlyTranslation.Name);

        var productUnit = (await host.CatalogAsync(service => service.GetProductUnitsAsync(product.Id))).Single(item => item.UnitId == unit.Id);
        var wholesale = await host.CatalogAsync(service =>
            service.SaveProductPriceAsync(product.Id, new SaveProductPriceRequest(productUnit.Id, "Wholesale", 13_500)));
        Assert.Equal("Wholesale", wholesale.PriceType);
        Assert.Equal(13_500, wholesale.AmountPaisa);
        Assert.True(wholesale.IsActive);
        Assert.Null(wholesale.EffectiveToUtc);
        await host.CatalogAsync(service =>
            service.SaveProductPriceAsync(product.Id, new SaveProductPriceRequest(productUnit.Id, "MinimumSale", 14_000)));
        await host.CatalogAsync(service =>
            service.SaveProductPriceAsync(product.Id, new SaveProductPriceRequest(productUnit.Id, "PurchaseReference", 12_000)));
        await host.CatalogAsync(service =>
            service.SaveProductPriceAsync(product.Id, new SaveProductPriceRequest(productUnit.Id, "Wholesale", 13_000)));
        await host.CatalogAsync(service =>
            service.SaveProductPriceAsync(product.Id, new SaveProductPriceRequest(productUnit.Id, "Retail", 16_000)));

        var prices = await host.CatalogAsync(service => service.GetProductPricesAsync(product.Id));
        Assert.Equal(6, prices.Count);
        var wholesaleHistory = prices.Where(item => item.PriceType == "Wholesale").OrderBy(item => item.EffectiveFromUtc).ToList();
        Assert.Equal(2, wholesaleHistory.Count);
        Assert.False(wholesaleHistory[0].IsActive);
        Assert.Equal(13_500, wholesaleHistory[0].AmountPaisa);
        Assert.NotNull(wholesaleHistory[0].EffectiveToUtc);
        Assert.True(wholesaleHistory[1].IsActive);
        Assert.Equal(13_000, wholesaleHistory[1].AmountPaisa);
        Assert.Equal(13_000, prices.Single(item => item.PriceType == "Wholesale" && item.IsActive).AmountPaisa);
        Assert.Equal(14_000, prices.Single(item => item.PriceType == "MinimumSale" && item.IsActive).AmountPaisa);
        Assert.Equal(12_000, prices.Single(item => item.PriceType == "PurchaseReference" && item.IsActive).AmountPaisa);
        Assert.Equal(16_000, prices.Single(item => item.PriceType == "Retail" && item.IsActive).AmountPaisa);
        var refreshed = (await host.CatalogAsync(service => service.GetProductsAsync())).Single(item => item.Id == product.Id);
        Assert.Equal(16_000, refreshed.SalePricePaisa);

        var invalidType = await Assert.ThrowsAsync<AppException>(() => host.CatalogAsync(service =>
            service.SaveProductPriceAsync(product.Id, new SaveProductPriceRequest(productUnit.Id, "Unknown", 1_000))));
        Assert.Equal("price_type_invalid", invalidType.Code);
        var negative = await Assert.ThrowsAsync<AppException>(() => host.CatalogAsync(service =>
            service.SaveProductPriceAsync(product.Id, new SaveProductPriceRequest(productUnit.Id, "Wholesale", -1))));
        Assert.Equal("price_invalid", negative.Code);
    }

    [Fact]
    public async Task Product_images_validate_content_store_files_keep_one_primary_and_delete_cleanly()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var unit = bootstrap.Units.Single(item => item.Code == "PC");
        var product = await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            null,
            "IMAGE-1",
            "Imaged Product",
            bootstrap.Categories.FirstOrDefault()?.Id,
            unit.Id,
            5_000,
            0,
            0,
            true)));
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        var jpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F' };

        var invalidType = await Assert.ThrowsAsync<AppException>(() => host.CatalogAsync(service =>
            service.SaveProductImageAsync(product.Id, new SaveProductImageRequest("x.gif", "image/gif", Convert.ToBase64String(png)))));
        Assert.Equal("product_image_invalid", invalidType.Code);
        var mismatched = await Assert.ThrowsAsync<AppException>(() => host.CatalogAsync(service =>
            service.SaveProductImageAsync(product.Id, new SaveProductImageRequest("x.jpg", "image/jpeg", Convert.ToBase64String(png)))));
        Assert.Equal("product_image_invalid", mismatched.Code);
        var badBase64 = await Assert.ThrowsAsync<AppException>(() => host.CatalogAsync(service =>
            service.SaveProductImageAsync(product.Id, new SaveProductImageRequest("x.png", "image/png", "not-base64"))));
        Assert.Equal("product_image_invalid", badBase64.Code);

        var first = await host.CatalogAsync(service => service.SaveProductImageAsync(product.Id,
            new SaveProductImageRequest("pixel.png", "image/png", Convert.ToBase64String(png), "Pixel", false)));
        Assert.True(first.IsPrimary);
        Assert.Equal(png.Length, first.ByteSize);
        Assert.Equal(64, first.Sha256.Length);
        var content = await host.CatalogAsync(service => service.GetProductImageContentAsync(product.Id, first.Id));
        Assert.Equal(png, content.Content);
        Assert.Equal("image/png", content.ContentType);

        var second = await host.CatalogAsync(service => service.SaveProductImageAsync(product.Id,
            new SaveProductImageRequest("photo.jpg", "image/jpeg", Convert.ToBase64String(jpeg), "Photo", false)));
        Assert.False(second.IsPrimary);
        var promoted = await host.CatalogAsync(service => service.SetPrimaryProductImageAsync(product.Id, second.Id));
        Assert.True(promoted.IsPrimary);
        var listed = await host.CatalogAsync(service => service.GetProductImagesAsync(product.Id));
        Assert.Equal(2, listed.Count);
        Assert.Equal(second.Id, listed[0].Id);
        Assert.Single(listed, item => item.IsPrimary);
        Assert.False(listed.Single(item => item.Id == first.Id).IsPrimary);

        var firstFullPath = Path.Combine(Path.GetDirectoryName(host.DatabasePath)!, first.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(firstFullPath));
        await host.CatalogAsync(async service =>
        {
            await service.DeleteProductImageAsync(product.Id, first.Id);
            return true;
        });
        Assert.False(File.Exists(firstFullPath));
        var listAfterDelete = await host.CatalogAsync(service => service.GetProductImagesAsync(product.Id));
        Assert.Equal(second.Id, Assert.Single(listAfterDelete).Id);

        await using var db = host.CreateContext();
        Assert.Equal(4, await db.AuditLogs.CountAsync(item => item.EntityType == nameof(ProductImage)));
    }

    private static async Task<long> AccountBalanceAsync(KiryanaDbContext db, string accountCode)
    {
        var accountId = await db.Accounts
            .Where(account => account.Code == accountCode)
            .Select(account => account.Id)
            .SingleAsync();
        return await db.JournalLines
            .Where(line => line.AccountId == accountId)
            .SumAsync(line => (long?)(line.DebitPaisa - line.CreditPaisa)) ?? 0;
    }

    private static async Task AssertJournalIntegrityAsync(KiryanaDbContext db)
    {
        var entries = await db.JournalEntries
            .Select(entry => new
            {
                entry.TotalDebitPaisa,
                entry.TotalCreditPaisa,
                LinesDebit = db.JournalLines.Where(line => line.JournalEntryId == entry.Id).Sum(line => (long?)line.DebitPaisa) ?? 0,
                LinesCredit = db.JournalLines.Where(line => line.JournalEntryId == entry.Id).Sum(line => (long?)line.CreditPaisa) ?? 0
            })
            .ToListAsync();
        Assert.All(entries, entry =>
        {
            Assert.Equal(entry.TotalDebitPaisa, entry.TotalCreditPaisa);
            Assert.Equal(entry.TotalDebitPaisa, entry.LinesDebit);
            Assert.Equal(entry.TotalCreditPaisa, entry.LinesCredit);
        });
    }
}
