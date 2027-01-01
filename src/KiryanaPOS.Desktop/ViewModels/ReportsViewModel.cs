using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Reports;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record DailySalesRow(
    string Date,
    string SalesText,
    string ReturnsText,
    string NetRevenueText,
    string GrossProfitText);

public sealed record PaymentMethodRow(
    string MethodName,
    string MoneyInText,
    string MoneyOutText,
    string NetText);

public sealed record TrialBalanceRow(
    string Code,
    string Name,
    string AccountTypeText,
    string DebitText,
    string CreditText);

public sealed record PartyBalanceRow(
    string PartyTypeText,
    string Name,
    string Phone,
    string BalanceText);

public sealed record FinancialStatementRow(string Code, string Name, string AccountTypeText, string BalanceText);

public sealed record StockReportRow(
    string Name,
    string Sku,
    string QuantityText,
    string AverageCostText,
    string ValueText,
    string ReorderText,
    string LowStockText);

public sealed record SlowMovingStockRow(
    string Name,
    string QuantityText,
    string ValueText,
    string LastSoldText,
    string AgeText);

public sealed record ExpiryReportRow(
    string ProductName,
    string BatchNumber,
    string ExpiryText,
    string RemainingText);

public partial class ReportsViewModel : PageViewModel
{
    private ReportOverviewDto? _report;
    private StockReportDto? _stockReport;
    private SlowMovingStockReportDto? _slowMovingReport;
    private InventoryBatchReportDto? _expiryReport;

    public ReportsViewModel(ApiClient api)
        : base(api)
    {
    }

    public override string PageTitleKey => "Reports.Title";

    [ObservableProperty]
    private string _fromDateText = string.Empty;

    [ObservableProperty]
    private string _toDateText = string.Empty;

    [ObservableProperty]
    private bool _hasReport;

    [ObservableProperty]
    private string _totalSales = "Rs 0.00";

    [ObservableProperty]
    private string _totalReturns = "Rs 0.00";

    [ObservableProperty]
    private string _netRevenue = "Rs 0.00";

    [ObservableProperty]
    private string _totalCogs = "Rs 0.00";

    [ObservableProperty]
    private string _grossProfit = "Rs 0.00";

    [ObservableProperty]
    private string _totalExpenses = "Rs 0.00";

    [ObservableProperty]
    private string _netProfit = "Rs 0.00";

    [ObservableProperty]
    private string _inventoryValue = "Rs 0.00";

    [ObservableProperty]
    private string _receivables = "Rs 0.00";

    [ObservableProperty]
    private string _payables = "Rs 0.00";

    [ObservableProperty]
    private bool _hasNoDailySales = true;

    public ObservableCollection<DailySalesRow> DailySales { get; } = [];

    public ObservableCollection<PaymentMethodRow> PaymentMethods { get; } = [];

    public ObservableCollection<TopProductRow> TopProducts { get; } = [];

    public ObservableCollection<TrialBalanceRow> TrialBalance { get; } = [];

    public ObservableCollection<PartyBalanceRow> PartyBalances { get; } = [];

    public ObservableCollection<FinancialStatementRow> IncomeStatement { get; } = [];

    public ObservableCollection<FinancialStatementRow> BalanceSheet { get; } = [];
    public ObservableCollection<StockReportRow> StockRows { get; } = [];
    public ObservableCollection<SlowMovingStockRow> SlowMovingRows { get; } = [];
    public ObservableCollection<ExpiryReportRow> ExpiringRows { get; } = [];
    public ObservableCollection<ExpiryReportRow> ExpiredRows { get; } = [];

    [ObservableProperty] private string _stockTotalValue = "Rs 0.00";
    [ObservableProperty] private string _slowMovingTotalValue = "Rs 0.00";
    [ObservableProperty] private string _slowMovingDaysText = string.Empty;

    [ObservableProperty] private string _statementNetIncome = "Rs 0.00";
    [ObservableProperty] private string _statementAssets = "Rs 0.00";
    [ObservableProperty] private string _statementLiabilities = "Rs 0.00";
    [ObservableProperty] private string _statementEquity = "Rs 0.00";

    public override Task LoadAsync() => RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(FromDateText) || string.IsNullOrWhiteSpace(ToDateText))
        {
            var bootstrap = await Api.GetBootstrapAsync();
            if (DateOnly.TryParseExact(bootstrap.Store.BusinessDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var today))
            {
                FromDateText = new DateOnly(today.Year, today.Month, 1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                ToDateText = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
        }

        await LoadReportCoreAsync();
    });

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private Task ExportCsvAsync() => RunAsync(async () =>
    {
        if (_report is null) return;
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KiryanaPOS", "Reports");
        Directory.CreateDirectory(root);
        var name = $"report-{_report.FromDate}-{_report.ToDate}.csv";
        var path = Path.Combine(root, name);
        var csv = new StringBuilder();
        csv.AppendLine("Section,Date or Name,Amount or Quantity,Details");
        Add("Summary", "Sales", _report.TotalSalesPaisa.ToString(CultureInfo.InvariantCulture), "paisa");
        Add("Summary", "Returns", _report.TotalReturnsPaisa.ToString(CultureInfo.InvariantCulture), "paisa");
        Add("Summary", "Net revenue", _report.NetRevenuePaisa.ToString(CultureInfo.InvariantCulture), "paisa");
        Add("Summary", "COGS", _report.TotalCogsPaisa.ToString(CultureInfo.InvariantCulture), "paisa");
        Add("Summary", "Gross profit", _report.GrossProfitPaisa.ToString(CultureInfo.InvariantCulture), "paisa");
        Add("Summary", "Expenses", _report.TotalExpensesPaisa.ToString(CultureInfo.InvariantCulture), "paisa");
        Add("Summary", "Net profit", _report.NetProfitPaisa.ToString(CultureInfo.InvariantCulture), "paisa");
        Add("Summary", "Inventory value", _report.InventoryValuePaisa.ToString(CultureInfo.InvariantCulture), "paisa");
        Add("Summary", "Receivables", _report.ReceivablesPaisa.ToString(CultureInfo.InvariantCulture), "paisa");
        Add("Summary", "Payables", _report.PayablesPaisa.ToString(CultureInfo.InvariantCulture), "paisa");
        foreach (var row in _report.DailySales) Add("Daily sales", row.Date, row.SalesPaisa.ToString(CultureInfo.InvariantCulture), $"returns={row.ReturnsPaisa}; net={row.NetRevenuePaisa}; grossProfit={row.GrossProfitPaisa}");
        foreach (var row in _report.PaymentMethods) Add("Payments", row.MethodName, row.NetPaisa.ToString(CultureInfo.InvariantCulture), $"in={row.MoneyInPaisa}; out={row.MoneyOutPaisa}");
        foreach (var row in _report.TopProducts) Add("Top products", row.ProductName, row.RevenuePaisa.ToString(CultureInfo.InvariantCulture), $"quantityMilli={row.QuantityMilli}; unit={row.UnitName}");
        foreach (var row in _report.TrialBalance) Add("Trial balance", row.Code, row.DebitBalancePaisa.ToString(CultureInfo.InvariantCulture), $"{row.Name}; credit={row.CreditBalancePaisa}; type={row.AccountType}");
        foreach (var row in _report.PartyBalances) Add("Party balances", row.Name, row.BalancePaisa.ToString(CultureInfo.InvariantCulture), $"{row.PartyType}; {row.Phone}");
        if (_report.FinancialStatements is { } statements)
        {
            foreach (var row in statements.IncomeStatement) Add("Income statement", row.Code, row.BalancePaisa.ToString(CultureInfo.InvariantCulture), $"{row.Name}; {row.AccountType}");
            foreach (var row in statements.BalanceSheet) Add("Balance sheet", row.Code, row.BalancePaisa.ToString(CultureInfo.InvariantCulture), $"{row.Name}; {row.AccountType}");
        }
        if (_stockReport is { } stock)
        {
            foreach (var row in stock.Items) Add("Stock", row.Name, row.InventoryValuePaisa.ToString(CultureInfo.InvariantCulture), $"sku={row.Sku}; qtyMilli={row.QuantityMilli}; avgCostMicroPaisa={row.AverageCostMicroPaisa}; reorderMilli={row.ReorderLevelMilli}; lowStock={row.IsLowStock}");
        }
        if (_slowMovingReport is { } slow)
        {
            foreach (var row in slow.Items) Add("Slow moving", row.Name, row.InventoryValuePaisa.ToString(CultureInfo.InvariantCulture), $"sku={row.Sku}; qtyMilli={row.QuantityMilli}; lastSold={row.LastSoldAtUtc:O}; days={row.DaysSinceLastSale}");
        }
        if (_expiryReport is { } expiry)
        {
            foreach (var row in expiry.ExpiringBatches) Add("Expiring batches", row.ProductName, row.RemainingQuantityMilli.ToString(CultureInfo.InvariantCulture), $"batch={row.BatchNumber}; expiry={row.ExpiryDate:yyyy-MM-dd}");
            foreach (var row in expiry.ExpiredBatches) Add("Expired batches", row.ProductName, row.RemainingQuantityMilli.ToString(CultureInfo.InvariantCulture), $"batch={row.BatchNumber}; expiry={row.ExpiryDate:yyyy-MM-dd}");
        }
        await File.WriteAllTextAsync(path, "\uFEFF" + csv, Encoding.UTF8);
        ShowStatusKey("Reports.Exported", path);

        void Add(string section, string nameText, string amount, string details) =>
            csv.AppendLine($"{Quote(section)},{Quote(nameText)},{Quote(amount)},{Quote(details)}");
        static string Quote(string value) => $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    });

    [RelayCommand]
    private async Task RunReportAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (!DateOnly.TryParseExact(FromDateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from)
            || !DateOnly.TryParseExact(ToDateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var to))
        {
            ShowErrorKey("Validation.DateInvalid");
            return;
        }

        await RunAsync(() => LoadReportCoreAsync(from, to));
    }

    protected override void OnLanguageChanged() => Project();

    private async Task LoadReportCoreAsync()
    {
        var from = DateOnly.ParseExact(FromDateText, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var to = DateOnly.ParseExact(ToDateText, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        await LoadReportCoreAsync(from, to);
    }

    private async Task LoadReportCoreAsync(DateOnly from, DateOnly to)
    {
        _report = await Api.GetReportAsync(from, to);
        _stockReport = await Api.GetStockReportAsync();
        _slowMovingReport = await Api.GetSlowMovingStockReportAsync();
        _expiryReport = await Api.GetExpiryReportAsync();
        FromDateText = _report.FromDate;
        ToDateText = _report.ToDate;
        HasReport = true;
        Project();
    }

    private void Project()
    {
        var report = _report;
        if (report is null)
        {
            return;
        }

        TotalSales = Formatters.Money(report.TotalSalesPaisa);
        TotalReturns = Formatters.Money(report.TotalReturnsPaisa);
        NetRevenue = Formatters.Money(report.NetRevenuePaisa);
        TotalCogs = Formatters.Money(report.TotalCogsPaisa);
        GrossProfit = Formatters.Money(report.GrossProfitPaisa);
        TotalExpenses = Formatters.Money(report.TotalExpensesPaisa);
        NetProfit = Formatters.Money(report.NetProfitPaisa);
        InventoryValue = Formatters.Money(report.InventoryValuePaisa);
        Receivables = Formatters.Money(report.ReceivablesPaisa);
        Payables = Formatters.Money(report.PayablesPaisa);

        IncomeStatement.Clear();
        BalanceSheet.Clear();
        var statements = report.FinancialStatements;
        if (statements is not null)
        {
            StatementNetIncome = Formatters.Money(statements.NetIncomePaisa);
            StatementAssets = Formatters.Money(statements.TotalAssetsPaisa);
            StatementLiabilities = Formatters.Money(statements.TotalLiabilitiesPaisa);
            StatementEquity = Formatters.Money(statements.TotalEquityPaisa);
            foreach (var item in statements.IncomeStatement)
                IncomeStatement.Add(new FinancialStatementRow(item.Code, item.Name,
                    Loc.GetOrRaw("AccountType." + item.AccountType, item.AccountType), Formatters.Money(item.BalancePaisa)));
            foreach (var item in statements.BalanceSheet)
                BalanceSheet.Add(new FinancialStatementRow(item.Code, item.Name,
                    Loc.GetOrRaw("AccountType." + item.AccountType, item.AccountType), Formatters.Money(item.BalancePaisa)));
        }

        DailySales.Clear();
        foreach (var item in report.DailySales)
        {
            DailySales.Add(new DailySalesRow(
                item.Date,
                Formatters.Money(item.SalesPaisa),
                Formatters.Money(item.ReturnsPaisa),
                Formatters.Money(item.NetRevenuePaisa),
                Formatters.Money(item.GrossProfitPaisa)));
        }

        HasNoDailySales = DailySales.Count == 0;

        PaymentMethods.Clear();
        foreach (var item in report.PaymentMethods)
        {
            PaymentMethods.Add(new PaymentMethodRow(
                item.MethodName,
                Formatters.Money(item.MoneyInPaisa),
                Formatters.Money(item.MoneyOutPaisa),
                Formatters.Money(item.NetPaisa)));
        }

        TopProducts.Clear();
        foreach (var item in report.TopProducts)
        {
            TopProducts.Add(new TopProductRow(
                item.ProductName,
                Formatters.QuantityWithUnit(item.QuantityMilli, item.UnitName),
                Formatters.Money(item.RevenuePaisa)));
        }

        TrialBalance.Clear();
        foreach (var item in report.TrialBalance)
        {
            TrialBalance.Add(new TrialBalanceRow(
                item.Code,
                item.Name,
                Loc.GetOrRaw("AccountType." + item.AccountType, item.AccountType),
                Formatters.Money(item.DebitBalancePaisa),
                Formatters.Money(item.CreditBalancePaisa)));
        }

        PartyBalances.Clear();
        foreach (var item in report.PartyBalances)
        {
            PartyBalances.Add(new PartyBalanceRow(
                Loc.GetOrRaw("PartyType." + item.PartyType, item.PartyType),
                item.Name,
                item.Phone ?? string.Empty,
                Formatters.Money(item.BalancePaisa)));
        }

        StockRows.Clear();
        if (_stockReport is { } stock)
        {
            StockTotalValue = Formatters.Money(stock.TotalValuePaisa);
            foreach (var item in stock.Items)
            {
                StockRows.Add(new StockReportRow(
                    item.Name,
                    item.Sku,
                    Formatters.QuantityWithUnit(item.QuantityMilli, item.UnitName),
                    Formatters.Money(WeightedAverageCost.ValuePaisa(1_000, item.AverageCostMicroPaisa)),
                    Formatters.Money(item.InventoryValuePaisa),
                    Formatters.QuantityWithUnit(item.ReorderLevelMilli, item.UnitName),
                    Loc.Get(item.IsLowStock ? "Reports.LowStockYes" : "Reports.LowStockNo")));
            }
        }

        SlowMovingRows.Clear();
        if (_slowMovingReport is { } slow)
        {
            SlowMovingTotalValue = Formatters.Money(slow.TotalValuePaisa);
            SlowMovingDaysText = Loc.Format("Reports.SlowMovingWindow", slow.Days, slow.ItemCount);
            foreach (var item in slow.Items)
            {
                SlowMovingRows.Add(new SlowMovingStockRow(
                    item.Name,
                    Formatters.QuantityWithUnit(item.QuantityMilli, item.UnitName),
                    Formatters.Money(item.InventoryValuePaisa),
                    item.LastSoldAtUtc is { } last ? Formatters.DateTime(last) : Loc.Get("Reports.NeverSold"),
                    item.DaysSinceLastSale is { } days ? Loc.Format("Reports.DaysAgo", days) : "-"));
            }
        }

        ExpiringRows.Clear();
        ExpiredRows.Clear();
        if (_expiryReport is { } expiry)
        {
            foreach (var item in expiry.ExpiringBatches)
            {
                ExpiringRows.Add(new ExpiryReportRow(
                    item.ProductName,
                    item.BatchNumber,
                    item.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "-",
                    Formatters.QuantityWithUnit(item.RemainingQuantityMilli, string.Empty)));
            }
            foreach (var item in expiry.ExpiredBatches)
            {
                ExpiredRows.Add(new ExpiryReportRow(
                    item.ProductName,
                    item.BatchNumber,
                    item.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "-",
                    Formatters.QuantityWithUnit(item.RemainingQuantityMilli, string.Empty)));
            }
        }
    }
}
