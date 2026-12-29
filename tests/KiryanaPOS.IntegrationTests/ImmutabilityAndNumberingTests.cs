using System.Collections.Concurrent;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Inventory;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Domain.Sales;
using KiryanaPOS.Infrastructure.Persistence;
using KiryanaPOS.IntegrationTests.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.IntegrationTests;

public sealed class ImmutabilityAndNumberingTests
{
    [Fact]
    public async Task Stock_balance_updates_use_rowversion_and_a_stale_writer_fails()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        Guid balanceId;
        await using (var setup = database.CreateContext())
        {
            var basics = await TestData.SeedBasicsAsync(setup);
            var fixture = await TestData.AddProductAsync(setup, basics);
            var balance = new StockBalance
            {
                BranchId = basics.Branch.Id,
                ProductId = fixture.Product.Id,
                QuantityMilli = 12_000,
                AverageCostMicroPaisa = 3_000_000_000
            };
            setup.StockBalances.Add(balance);
            await setup.SaveChangesAsync();
            balanceId = balance.Id;
        }

        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var firstCopy = await first.StockBalances.SingleAsync(x => x.Id == balanceId);
        var secondCopy = await second.StockBalances.SingleAsync(x => x.Id == balanceId);
        Assert.Equal(1, firstCopy.RowVersion);

        firstCopy.QuantityMilli = 11_000;
        await first.SaveChangesAsync();
        Assert.Equal(2, firstCopy.RowVersion);

        secondCopy.QuantityMilli = 9_000;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());

        await using var verify = database.CreateContext();
        var stored = await verify.StockBalances.AsNoTracking().SingleAsync(x => x.Id == balanceId);
        Assert.Equal(11_000, stored.QuantityMilli);
        Assert.Equal(2, stored.RowVersion);
    }

    [Fact]
    public async Task Posted_documents_and_ledgers_cannot_be_deleted_or_updated_through_orm_or_raw_sql()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        Guid saleId;
        Guid movementId;
        Guid customerLedgerId;
        Guid journalLineId;
        Guid auditLogId;
        Guid draftAdjustmentId;
        Guid postedAdjustmentId;

        await using (var setup = database.CreateContext())
        {
            var basics = await TestData.SeedBasicsAsync(setup);
            var fixture = await TestData.AddProductAsync(setup, basics);
            var customer = TestData.CreateCustomer(basics);
            setup.Customers.Add(customer);

            var sale = TestData.CreateValidSale(basics, customerId: null, "INV-LOCK-1");
            setup.Sales.Add(sale);
            saleId = sale.Id;

            var movement = new StockMovement
            {
                StoreId = basics.Store.Id,
                BranchId = basics.Branch.Id,
                ProductId = fixture.Product.Id,
                MovementType = StockMovementType.AdjustmentIncrease,
                QuantityInMilli = 1_000,
                UnitCostMicroPaisa = 3_000_000_000,
                TotalCostPaisa = 3_000,
                BalanceAfterMilli = 1_000,
                SourceDocumentType = DocumentType.StockAdjustment
            };
            setup.StockMovements.Add(movement);
            movementId = movement.Id;

            var ledger = new CustomerLedgerEntry
            {
                StoreId = basics.Store.Id,
                BranchId = basics.Branch.Id,
                CustomerId = customer.Id,
                EntryType = CustomerLedgerEntryType.OpeningBalance,
                DebitPaisa = 1_000,
                BalanceAfterPaisa = 1_000
            };
            setup.CustomerLedgerEntries.Add(ledger);
            customerLedgerId = ledger.Id;

            var journal = TestData.CreateBalancedJournal(basics, "JV-LOCK-1");
            var line = new JournalLine
            {
                JournalEntryId = journal.Id,
                LineNumber = 1,
                AccountId = basics.CashAccount.Id,
                DebitPaisa = 1_000
            };
            setup.AddRange(journal, line);
            journalLineId = line.Id;

            var audit = new AuditLog
            {
                StoreId = basics.Store.Id,
                Action = "Test",
                EntityType = "Sale",
                EntityId = sale.Id.ToString(),
                Outcome = "Success"
            };
            setup.AuditLogs.Add(audit);
            auditLogId = audit.Id;

            var draftAdjustment = new StockAdjustment
            {
                StoreId = basics.Store.Id,
                BranchId = basics.Branch.Id,
                DocumentNumber = "ADJ-DRAFT-1",
                AdjustmentType = AdjustmentType.Increase,
                Reason = "Draft",
                Status = AdjustmentStatus.Draft
            };
            var postedAdjustment = new StockAdjustment
            {
                StoreId = basics.Store.Id,
                BranchId = basics.Branch.Id,
                DocumentNumber = "ADJ-POSTED-1",
                AdjustmentType = AdjustmentType.Increase,
                Reason = "Posted",
                Status = AdjustmentStatus.Posted
            };
            setup.StockAdjustments.AddRange(draftAdjustment, postedAdjustment);
            draftAdjustmentId = draftAdjustment.Id;
            postedAdjustmentId = postedAdjustment.Id;

            await setup.SaveChangesAsync();
        }

        await using (var db = database.CreateContext())
        {
            var sale = await db.Sales.SingleAsync(x => x.Id == saleId);
            db.Sales.Remove(sale);
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
            Assert.Contains("Physical deletion", exception.Message);
        }

        await using (var db = database.CreateContext())
        {
            var saleException = await Assert.ThrowsAsync<SqliteException>(() =>
                db.Database.ExecuteSqlRawAsync("DELETE FROM \"Sales\" WHERE \"Id\" = {0}", saleId));
            Assert.Contains("Posted sales cannot be deleted", saleException.Message);

            var movementException = await Assert.ThrowsAsync<SqliteException>(() =>
                db.Database.ExecuteSqlRawAsync(
                    "UPDATE \"StockMovements\" SET \"BalanceAfterMilli\" = 2000 WHERE \"Id\" = {0}",
                    movementId));
            Assert.Contains("StockMovements are immutable", movementException.Message);

            var ledgerDelete = await Assert.ThrowsAsync<SqliteException>(() =>
                db.Database.ExecuteSqlRawAsync("DELETE FROM \"CustomerLedgerEntries\" WHERE \"Id\" = {0}", customerLedgerId));
            Assert.Contains("CustomerLedgerEntries are immutable", ledgerDelete.Message);

            var lineUpdate = await Assert.ThrowsAsync<SqliteException>(() =>
                db.Database.ExecuteSqlRawAsync(
                    "UPDATE \"JournalLines\" SET \"DebitPaisa\" = 999 WHERE \"Id\" = {0}",
                    journalLineId));
            Assert.Contains("JournalLines are immutable", lineUpdate.Message);

            var auditUpdate = await Assert.ThrowsAsync<SqliteException>(() =>
                db.Database.ExecuteSqlRawAsync(
                    "UPDATE \"AuditLogs\" SET \"Outcome\" = 'Changed' WHERE \"Id\" = {0}",
                    auditLogId));
            Assert.Contains("AuditLogs are immutable", auditUpdate.Message);

            var draftDelete = await db.Database.ExecuteSqlRawAsync(
                "DELETE FROM \"StockAdjustments\" WHERE \"Id\" = {0}",
                draftAdjustmentId);
            Assert.Equal(1, draftDelete);

            var postedDelete = await Assert.ThrowsAsync<SqliteException>(() =>
                db.Database.ExecuteSqlRawAsync(
                    "DELETE FROM \"StockAdjustments\" WHERE \"Id\" = {0}",
                    postedAdjustmentId));
            Assert.Contains("Only draft stock adjustments", postedDelete.Message);
        }
    }

    [Fact]
    public async Task Number_allocator_is_transactional_unique_per_series_and_requires_a_transaction()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        Guid storeId;
        Guid branchId;
        await using (var setup = database.CreateContext())
        {
            var basics = await TestData.SeedBasicsAsync(setup);
            storeId = basics.Store.Id;
            branchId = basics.Branch.Id;
        }

        await using (var db = database.CreateContext())
        {
            var allocator = new NumberSequenceAllocator(db);
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                allocator.AllocateAsync(storeId, branchId, DocumentType.Sale, new DateOnly(2026, 12, 29)));
        }

        await using (var db = database.CreateContext())
        {
            await using var transaction = await db.BeginImmediateAsync();
            var allocator = new NumberSequenceAllocator(db);

            var first = await allocator.AllocateAsync(
                storeId, branchId, DocumentType.Sale, new DateOnly(2026, 12, 29),
                seriesCode: "POS", prefix: "INV-", paddingLength: 6, resetPolicy: SequenceResetPolicy.Yearly);
            var second = await allocator.AllocateAsync(
                storeId, branchId, DocumentType.Sale, new DateOnly(2026, 12, 29),
                seriesCode: "POS", prefix: "INV-", paddingLength: 6, resetPolicy: SequenceResetPolicy.Yearly);

            Assert.Equal("INV-2026-000001", first.DocumentNumber);
            Assert.Equal("INV-2026-000002", second.DocumentNumber);
            Assert.Equal("2026", first.PeriodKey);
            await transaction.CommitAsync();
        }

        await using (var db = database.CreateContext())
        {
            await using var transaction = await db.BeginImmediateAsync();
            var allocator = new NumberSequenceAllocator(db);
            var third = await allocator.AllocateAsync(
                storeId, branchId, DocumentType.Sale, new DateOnly(2026, 12, 29),
                seriesCode: "POS", prefix: "INV-", paddingLength: 6, resetPolicy: SequenceResetPolicy.Yearly);

            Assert.Equal("INV-2026-000003", third.DocumentNumber);
            await transaction.RollbackAsync();
        }

        await using (var db = database.CreateContext())
        {
            await using var transaction = await db.BeginImmediateAsync();
            var allocator = new NumberSequenceAllocator(db);
            var afterRollback = await allocator.AllocateAsync(
                storeId, branchId, DocumentType.Sale, new DateOnly(2026, 12, 29),
                seriesCode: "POS", prefix: "INV-", paddingLength: 6, resetPolicy: SequenceResetPolicy.Yearly);
            var dailyReceipt = await allocator.AllocateAsync(
                storeId, branchId, DocumentType.Payment, new DateOnly(2026, 12, 29),
                seriesCode: "RCP", prefix: "RCP-", paddingLength: 4, resetPolicy: SequenceResetPolicy.Daily);

            Assert.Equal("INV-2026-000003", afterRollback.DocumentNumber);
            Assert.Equal("RCP-20261229-0001", dailyReceipt.DocumentNumber);
            await transaction.CommitAsync();
        }

        await using (var verify = database.CreateContext())
        {
            var sequences = await verify.NumberSequences.ToListAsync();
            Assert.Equal(2, sequences.Count);
            var yearly = Assert.Single(sequences, x => x.DocumentType == DocumentType.Sale);
            Assert.Equal(4, yearly.NextNumber);
            Assert.Equal(6, yearly.PaddingLength);
            Assert.Equal("POS", yearly.SeriesCode);
            Assert.Equal("2026", yearly.PeriodKey);
            Assert.Equal(4, yearly.RowVersion);
            Assert.Equal("20261229", sequences.Single(x => x.DocumentType == DocumentType.Payment).PeriodKey);
        }
    }

    [Fact]
    public async Task Concurrent_terminal_allocations_never_duplicate_a_document_number()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        Guid storeId;
        Guid branchId;
        await using (var setup = database.CreateContext())
        {
            var basics = await TestData.SeedBasicsAsync(setup);
            storeId = basics.Store.Id;
            branchId = basics.Branch.Id;
        }

        const int workers = 5;
        const int perWorker = 4;
        var allocated = new ConcurrentBag<string>();

        var tasks = Enumerable.Range(0, workers).Select(async _ =>
        {
            for (var i = 0; i < perWorker; i++)
            {
                await using var db = database.CreateContext();
                await using var transaction = await db.BeginImmediateAsync();
                var allocator = new NumberSequenceAllocator(db);
                var result = await allocator.AllocateAsync(
                    storeId, branchId, DocumentType.Sale, new DateOnly(2026, 12, 29),
                    seriesCode: "POS", prefix: "INV-", paddingLength: 6, resetPolicy: SequenceResetPolicy.Yearly);
                await transaction.CommitAsync();
                allocated.Add(result.DocumentNumber);
            }
        });

        await Task.WhenAll(tasks);

        var expected = Enumerable.Range(1, workers * perWorker)
            .Select(number => $"INV-2026-{number:D6}")
            .OrderBy(number => number, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(expected, allocated.OrderBy(number => number, StringComparer.Ordinal).ToArray());

        await using var verify = database.CreateContext();
        var sequence = await verify.NumberSequences.SingleAsync(x => x.DocumentType == DocumentType.Sale);
        Assert.Equal(workers * perWorker + 1, sequence.NextNumber);
    }
}
