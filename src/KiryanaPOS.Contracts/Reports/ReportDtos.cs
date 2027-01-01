namespace KiryanaPOS.Contracts.Reports;

public sealed record DashboardSaleDto(
    Guid Id,
    string DocumentNumber,
    DateTimeOffset SaleDateUtc,
    string? CustomerName,
    long GrandTotalPaisa,
    long CreditPaisa,
    string Status);

public sealed record LowStockDto(
    Guid ProductId,
    string Sku,
    string Name,
    string UnitName,
    long StockQuantityMilli,
    long ReorderLevelMilli);

public sealed record TopProductDto(
    string ProductName,
    string UnitName,
    long QuantityMilli,
    long RevenuePaisa);

public sealed record DashboardDto(
    string BusinessDate,
    long TodaySalesPaisa,
    long TodayReturnsPaisa,
    int TodaySaleCount,
    long MonthRevenuePaisa,
    long MonthGrossProfitPaisa,
    long ReceivablesPaisa,
    long PayablesPaisa,
    long InventoryValuePaisa,
    int LowStockCount,
    long CashInDrawerPaisa,
    bool CashSessionOpen,
    IReadOnlyList<DashboardSaleDto> RecentSales,
    IReadOnlyList<LowStockDto> LowStockItems,
    IReadOnlyList<TopProductDto> TopProducts);

public sealed record DailySalesDto(
    string Date,
    long SalesPaisa,
    long ReturnsPaisa,
    long NetRevenuePaisa,
    long GrossProfitPaisa);

public sealed record PaymentMethodSummaryDto(
    string MethodName,
    long MoneyInPaisa,
    long MoneyOutPaisa,
    long NetPaisa);

public sealed record TrialBalanceRowDto(
    string Code,
    string Name,
    string AccountType,
    long DebitBalancePaisa,
    long CreditBalancePaisa);

public sealed record FinancialStatementRowDto(string Code, string Name, string AccountType, long BalancePaisa);

public sealed record FinancialStatementsDto(
    IReadOnlyList<FinancialStatementRowDto> IncomeStatement,
    IReadOnlyList<FinancialStatementRowDto> BalanceSheet,
    long TotalIncomePaisa,
    long TotalExpensesPaisa,
    long NetIncomePaisa,
    long TotalAssetsPaisa,
    long TotalLiabilitiesPaisa,
    long TotalEquityPaisa);

public sealed record PartyBalanceDto(
    string PartyType,
    string Name,
    string? Phone,
    long BalancePaisa);

public sealed record StockReportRowDto(
    Guid ProductId,
    string Sku,
    string Name,
    string UnitName,
    long QuantityMilli,
    long AverageCostMicroPaisa,
    long InventoryValuePaisa,
    long ReorderLevelMilli,
    bool IsLowStock);

public sealed record StockReportDto(
    IReadOnlyList<StockReportRowDto> Items,
    long TotalValuePaisa);

public sealed record SlowMovingStockDto(
    Guid ProductId,
    string Sku,
    string Name,
    string UnitName,
    long QuantityMilli,
    long InventoryValuePaisa,
    long ReorderLevelMilli,
    DateTimeOffset? LastSoldAtUtc,
    int? DaysSinceLastSale);

public sealed record SlowMovingStockReportDto(
    int Days,
    int ItemCount,
    long TotalValuePaisa,
    IReadOnlyList<SlowMovingStockDto> Items);

public sealed record ReportOverviewDto(
    string FromDate,
    string ToDate,
    long TotalSalesPaisa,
    long TotalReturnsPaisa,
    long NetRevenuePaisa,
    long TotalCogsPaisa,
    long GrossProfitPaisa,
    long TotalExpensesPaisa,
    long NetProfitPaisa,
    long InventoryValuePaisa,
    long ReceivablesPaisa,
    long PayablesPaisa,
    IReadOnlyList<DailySalesDto> DailySales,
    IReadOnlyList<PaymentMethodSummaryDto> PaymentMethods,
    IReadOnlyList<TopProductDto> TopProducts,
    IReadOnlyList<TrialBalanceRowDto> TrialBalance,
    IReadOnlyList<PartyBalanceDto> PartyBalances,
    FinancialStatementsDto? FinancialStatements = null);
