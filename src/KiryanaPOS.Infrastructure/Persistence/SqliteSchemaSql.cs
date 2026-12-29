namespace KiryanaPOS.Infrastructure.Persistence;

/// <summary>SQL objects appended to migrations that EF Core cannot express in model metadata.</summary>
internal static class SqliteSchemaSql
{
    public const string InitialImmutabilityTriggers = """
                CREATE TRIGGER "TR_StockMovements_NoUpdate" BEFORE UPDATE ON "StockMovements" BEGIN SELECT RAISE(ABORT, 'StockMovements are immutable'); END;
                CREATE TRIGGER "TR_StockMovements_NoDelete" BEFORE DELETE ON "StockMovements" BEGIN SELECT RAISE(ABORT, 'StockMovements are immutable'); END;
                CREATE TRIGGER "TR_CustomerLedgerEntries_NoUpdate" BEFORE UPDATE ON "CustomerLedgerEntries" BEGIN SELECT RAISE(ABORT, 'CustomerLedgerEntries are immutable'); END;
                CREATE TRIGGER "TR_CustomerLedgerEntries_NoDelete" BEFORE DELETE ON "CustomerLedgerEntries" BEGIN SELECT RAISE(ABORT, 'CustomerLedgerEntries are immutable'); END;
                CREATE TRIGGER "TR_SupplierLedgerEntries_NoUpdate" BEFORE UPDATE ON "SupplierLedgerEntries" BEGIN SELECT RAISE(ABORT, 'SupplierLedgerEntries are immutable'); END;
                CREATE TRIGGER "TR_SupplierLedgerEntries_NoDelete" BEFORE DELETE ON "SupplierLedgerEntries" BEGIN SELECT RAISE(ABORT, 'SupplierLedgerEntries are immutable'); END;
                CREATE TRIGGER "TR_JournalLines_NoUpdate" BEFORE UPDATE ON "JournalLines" BEGIN SELECT RAISE(ABORT, 'JournalLines are immutable'); END;
                CREATE TRIGGER "TR_JournalLines_NoDelete" BEFORE DELETE ON "JournalLines" BEGIN SELECT RAISE(ABORT, 'JournalLines are immutable'); END;
                CREATE TRIGGER "TR_AuditLogs_NoUpdate" BEFORE UPDATE ON "AuditLogs" BEGIN SELECT RAISE(ABORT, 'AuditLogs are immutable'); END;
                CREATE TRIGGER "TR_AuditLogs_NoDelete" BEFORE DELETE ON "AuditLogs" BEGIN SELECT RAISE(ABORT, 'AuditLogs are immutable'); END;
                CREATE TRIGGER "TR_CashTransactions_NoUpdate" BEFORE UPDATE ON "CashTransactions" BEGIN SELECT RAISE(ABORT, 'CashTransactions are immutable'); END;
                CREATE TRIGGER "TR_CashTransactions_NoDelete" BEFORE DELETE ON "CashTransactions" BEGIN SELECT RAISE(ABORT, 'CashTransactions are immutable'); END;
                CREATE TRIGGER "TR_SaleItems_NoUpdate" BEFORE UPDATE ON "SaleItems" BEGIN SELECT RAISE(ABORT, 'SaleItems are immutable'); END;
                CREATE TRIGGER "TR_SaleItems_NoDelete" BEFORE DELETE ON "SaleItems" BEGIN SELECT RAISE(ABORT, 'SaleItems are immutable'); END;
                CREATE TRIGGER "TR_SaleReturnItems_NoUpdate" BEFORE UPDATE ON "SaleReturnItems" BEGIN SELECT RAISE(ABORT, 'SaleReturnItems are immutable'); END;
                CREATE TRIGGER "TR_SaleReturnItems_NoDelete" BEFORE DELETE ON "SaleReturnItems" BEGIN SELECT RAISE(ABORT, 'SaleReturnItems are immutable'); END;
                CREATE TRIGGER "TR_PurchaseItems_NoUpdate" BEFORE UPDATE ON "PurchaseItems" BEGIN SELECT RAISE(ABORT, 'PurchaseItems are immutable'); END;
                CREATE TRIGGER "TR_PurchaseItems_NoDelete" BEFORE DELETE ON "PurchaseItems" BEGIN SELECT RAISE(ABORT, 'PurchaseItems are immutable'); END;
                CREATE TRIGGER "TR_PurchaseReturnItems_NoUpdate" BEFORE UPDATE ON "PurchaseReturnItems" BEGIN SELECT RAISE(ABORT, 'PurchaseReturnItems are immutable'); END;
                CREATE TRIGGER "TR_PurchaseReturnItems_NoDelete" BEFORE DELETE ON "PurchaseReturnItems" BEGIN SELECT RAISE(ABORT, 'PurchaseReturnItems are immutable'); END;
                CREATE TRIGGER "TR_Sales_NoDelete" BEFORE DELETE ON "Sales" BEGIN SELECT RAISE(ABORT, 'Posted sales cannot be deleted'); END;
                CREATE TRIGGER "TR_SaleReturns_NoDelete" BEFORE DELETE ON "SaleReturns" BEGIN SELECT RAISE(ABORT, 'Sale returns cannot be deleted'); END;
                CREATE TRIGGER "TR_Purchases_NoDelete" BEFORE DELETE ON "Purchases" BEGIN SELECT RAISE(ABORT, 'Posted purchases cannot be deleted'); END;
                CREATE TRIGGER "TR_PurchaseReturns_NoDelete" BEFORE DELETE ON "PurchaseReturns" BEGIN SELECT RAISE(ABORT, 'Purchase returns cannot be deleted'); END;
                CREATE TRIGGER "TR_Payments_NoDelete" BEFORE DELETE ON "Payments" BEGIN SELECT RAISE(ABORT, 'Payments cannot be deleted'); END;
                CREATE TRIGGER "TR_Expenses_NoDelete" BEFORE DELETE ON "Expenses" BEGIN SELECT RAISE(ABORT, 'Expenses cannot be deleted'); END;
                CREATE TRIGGER "TR_JournalEntries_NoDelete" BEFORE DELETE ON "JournalEntries" BEGIN SELECT RAISE(ABORT, 'Journal entries cannot be deleted'); END;
                CREATE TRIGGER "TR_StockBalances_NoDelete" BEFORE DELETE ON "StockBalances" BEGIN SELECT RAISE(ABORT, 'Stock balance projections cannot be deleted'); END;
                CREATE TRIGGER "TR_StockAdjustments_NoDeletePosted" BEFORE DELETE ON "StockAdjustments" WHEN OLD."Status" <> 'Draft' BEGIN SELECT RAISE(ABORT, 'Only draft stock adjustments may be deleted'); END;
                CREATE TRIGGER "TR_StockCounts_NoDeletePosted" BEFORE DELETE ON "StockCounts" WHEN OLD."Status" <> 'Draft' BEGIN SELECT RAISE(ABORT, 'Only draft stock counts may be deleted'); END;
                CREATE TRIGGER "TR_StockTransfers_NoDeletePosted" BEFORE DELETE ON "StockTransfers" WHEN OLD."Status" <> 'Draft' BEGIN SELECT RAISE(ABORT, 'Only draft stock transfers may be deleted'); END;
""";
}
