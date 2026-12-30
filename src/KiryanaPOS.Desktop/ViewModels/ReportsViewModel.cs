using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Reports;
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

public partial class ReportsViewModel : PageViewModel
{
    private ReportOverviewDto? _report;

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
    }
}
