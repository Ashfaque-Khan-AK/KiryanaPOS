using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Reports;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record DashboardSaleRow(
    string DocumentNumber,
    string DateText,
    string CustomerText,
    string TotalText,
    string CreditText,
    string StatusText);

public sealed record LowStockRow(
    string Sku,
    string Name,
    string StockText,
    string ReorderText);

public sealed record TopProductRow(
    string Name,
    string QuantityText,
    string RevenueText);

public partial class DashboardViewModel : PageViewModel
{
    private DashboardDto? _dashboard;

    public DashboardViewModel(ApiClient api)
        : base(api)
    {
    }

    public override string PageTitleKey => "Dashboard.Title";

    [ObservableProperty]
    private bool _hasData;

    [ObservableProperty]
    private string _businessDate = string.Empty;

    [ObservableProperty]
    private string _todaySales = "Rs 0.00";

    [ObservableProperty]
    private string _todayReturns = "Rs 0.00";

    [ObservableProperty]
    private string _todaySaleCount = "0";

    [ObservableProperty]
    private string _monthRevenue = "Rs 0.00";

    [ObservableProperty]
    private string _monthGrossProfit = "Rs 0.00";

    [ObservableProperty]
    private string _receivables = "Rs 0.00";

    [ObservableProperty]
    private string _payables = "Rs 0.00";

    [ObservableProperty]
    private string _inventoryValue = "Rs 0.00";

    [ObservableProperty]
    private string _lowStockCount = "0";

    [ObservableProperty]
    private string _cashInDrawer = "Rs 0.00";

    [ObservableProperty]
    private string _cashSessionState = string.Empty;

    [ObservableProperty]
    private bool _hasNoRecentSales = true;

    [ObservableProperty]
    private bool _hasNoLowStock = true;

    [ObservableProperty]
    private bool _hasNoTopProducts = true;

    public ObservableCollection<DashboardSaleRow> RecentSales { get; } = [];

    public ObservableCollection<LowStockRow> LowStockItems { get; } = [];

    public ObservableCollection<TopProductRow> TopProducts { get; } = [];

    public override Task LoadAsync() => RunAsync(async () =>
    {
        _dashboard = await Api.GetDashboardAsync();
        HasData = true;
        Project();
    });

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    protected override void OnLanguageChanged() => Project();

    private void Project()
    {
        var dashboard = _dashboard;
        if (dashboard is null)
        {
            return;
        }

        BusinessDate = dashboard.BusinessDate;
        TodaySales = Formatters.Money(dashboard.TodaySalesPaisa);
        TodayReturns = Formatters.Money(dashboard.TodayReturnsPaisa);
        TodaySaleCount = dashboard.TodaySaleCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        MonthRevenue = Formatters.Money(dashboard.MonthRevenuePaisa);
        MonthGrossProfit = Formatters.Money(dashboard.MonthGrossProfitPaisa);
        Receivables = Formatters.Money(dashboard.ReceivablesPaisa);
        Payables = Formatters.Money(dashboard.PayablesPaisa);
        InventoryValue = Formatters.Money(dashboard.InventoryValuePaisa);
        LowStockCount = dashboard.LowStockCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        CashInDrawer = Formatters.Money(dashboard.CashInDrawerPaisa);
        CashSessionState = Loc.Get(dashboard.CashSessionOpen ? "Cash.SessionOpen" : "Cash.SessionClosed");

        RecentSales.Clear();
        foreach (var sale in dashboard.RecentSales)
        {
            RecentSales.Add(new DashboardSaleRow(
                sale.DocumentNumber,
                Formatters.DateTime(sale.SaleDateUtc),
                DisplayText.Customer(sale.CustomerName),
                Formatters.Money(sale.GrandTotalPaisa),
                Formatters.Money(sale.CreditPaisa),
                DisplayText.Status(sale.Status)));
        }

        LowStockItems.Clear();
        foreach (var item in dashboard.LowStockItems)
        {
            LowStockItems.Add(new LowStockRow(
                item.Sku,
                item.Name,
                Formatters.QuantityWithUnit(item.StockQuantityMilli, item.UnitName),
                Formatters.QuantityWithUnit(item.ReorderLevelMilli, item.UnitName)));
        }

        TopProducts.Clear();
        foreach (var item in dashboard.TopProducts)
        {
            TopProducts.Add(new TopProductRow(
                item.ProductName,
                Formatters.QuantityWithUnit(item.QuantityMilli, item.UnitName),
                Formatters.Money(item.RevenuePaisa)));
        }

        HasNoRecentSales = RecentSales.Count == 0;
        HasNoLowStock = LowStockItems.Count == 0;
        HasNoTopProducts = TopProducts.Count == 0;
    }
}
