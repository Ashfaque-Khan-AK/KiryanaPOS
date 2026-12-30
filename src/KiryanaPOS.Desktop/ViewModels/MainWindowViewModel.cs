using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Desktop.Localization;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private readonly Dictionary<string, PageViewModel> _pages = new(StringComparer.Ordinal);
    private BootstrapDto? _bootstrap;

    [ObservableProperty]
    private LanguageOption _selectedLanguage;

    [ObservableProperty]
    private NavigationItem? _selectedNavigationItem;

    [ObservableProperty]
    private PageViewModel? _currentPage;

    [ObservableProperty]
    private FlowDirection _flowDirection = FlowDirection.LeftToRight;

    [ObservableProperty]
    private string _storeName = string.Empty;

    [ObservableProperty]
    private string _businessDateText = string.Empty;

    [ObservableProperty]
    private string _cashStatusText = string.Empty;

    [ObservableProperty]
    private bool _cashSessionOpen;

    [ObservableProperty]
    private bool _hasConnectionError;

    [ObservableProperty]
    private string _connectionError = string.Empty;

    public MainWindowViewModel()
        : this(new ApiClient())
    {
    }

    public MainWindowViewModel(ApiClient api)
    {
        _api = api;
        var localization = LocalizationManager.Instance;
        Languages = new ObservableCollection<LanguageOption>(localization.Languages);
        _selectedLanguage = localization.CurrentLanguage;
        _flowDirection = localization.FlowDirection;

        NavigationItems =
        [
            new NavigationItem("NavDashboard", "▦"),
            new NavigationItem("NavPos", "🛒"),
            new NavigationItem("NavProducts", "📦"),
            new NavigationItem("NavPurchases", "🚚"),
            new NavigationItem("NavSales", "🧾"),
            new NavigationItem("NavParties", "👥"),
            new NavigationItem("NavCash", "💵"),
            new NavigationItem("NavReports", "📊")
        ];

        localization.LanguageChanged += OnLanguageChanged;
        _selectedNavigationItem = NavigationItems[0];
        CurrentPage = GetOrCreatePage(_selectedNavigationItem);
        _ = ActivateAsync(_selectedNavigationItem);
    }

    public ObservableCollection<LanguageOption> Languages { get; }

    public ObservableCollection<NavigationItem> NavigationItems { get; }

    public string AppTitle => LocalizationManager.Instance.Get("AppTitle");

    public string LanguageLabel => LocalizationManager.Instance.Get("LanguageLabel");

    public string CashLabel => LocalizationManager.Instance.Get("Shell.CashStatus");

    public string OfflineLabel => LocalizationManager.Instance.Get("Shell.LocalOnlyNote");

    public string RetryLabel => LocalizationManager.Instance.Get("Common.Retry");

    public string ConnectionErrorTitle => LocalizationManager.Instance.Get("Shell.ConnectionErrorTitle");

    partial void OnSelectedLanguageChanged(LanguageOption value)
    {
        if (value is not null)
        {
            LocalizationManager.Instance.SetLanguage(value.Code);
        }
    }

    partial void OnSelectedNavigationItemChanged(NavigationItem? value)
    {
        if (value is not null)
        {
            _ = ActivateAsync(value);
        }
    }

    [RelayCommand]
    private Task RetryAsync()
    {
        var selected = SelectedNavigationItem ?? NavigationItems[0];
        return ActivateAsync(selected);
    }

    private PageViewModel GetOrCreatePage(NavigationItem item)
    {
        if (_pages.TryGetValue(item.Key, out var existing))
        {
            return existing;
        }

        PageViewModel page = item.Key switch
        {
            "NavPos" => new PosViewModel(_api),
            "NavProducts" => new ProductsViewModel(_api),
            "NavPurchases" => new PurchasesViewModel(_api),
            "NavSales" => new SalesViewModel(_api),
            "NavParties" => new PartiesViewModel(_api),
            "NavCash" => new CashViewModel(_api),
            "NavReports" => new ReportsViewModel(_api),
            _ => new DashboardViewModel(_api)
        };
        page.DataChanged += OnPageDataChanged;
        _pages[item.Key] = page;
        return page;
    }

    private void OnPageDataChanged(object? sender, EventArgs e)
    {
        _ = RefreshShellAsync();
    }

    private async Task ActivateAsync(NavigationItem item)
    {
        var page = GetOrCreatePage(item);
        CurrentPage = page;
        await Task.WhenAll(page.LoadAsync(), RefreshShellAsync());
    }

    private async Task RefreshShellAsync()
    {
        try
        {
            _bootstrap = await _api.GetBootstrapAsync();
            HasConnectionError = false;
            ConnectionError = string.Empty;
            StoreName = $"{_bootstrap.Store.StoreName} · {_bootstrap.Store.BranchName}";
            BusinessDateText = $"{(LocalizationManager.Instance.Get("Shell.BusinessDate"))}: {_bootstrap.Store.BusinessDate}";
            CashSessionOpen = _bootstrap.Store.OpenCashSession is not null;
            CashStatusText = _bootstrap.Store.OpenCashSession is { } session
                ? $"{LocalizationManager.Instance.Get("Cash.SessionOpen")} · {session.DocumentNumber} · {Formatters.Money(session.ExpectedCashPaisa)}"
                : LocalizationManager.Instance.Get("Cash.SessionClosed");
        }
        catch (Exception exception)
        {
            HasConnectionError = true;
            ConnectionError = DisplayText.Error(exception);
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        FlowDirection = LocalizationManager.Instance.FlowDirection;
        OnPropertyChanged(nameof(AppTitle));
        OnPropertyChanged(nameof(LanguageLabel));
        OnPropertyChanged(nameof(CashLabel));
        OnPropertyChanged(nameof(OfflineLabel));
        OnPropertyChanged(nameof(RetryLabel));
        OnPropertyChanged(nameof(ConnectionErrorTitle));
        if (_bootstrap is not null)
        {
            BusinessDateText = $"{(LocalizationManager.Instance.Get("Shell.BusinessDate"))}: {_bootstrap.Store.BusinessDate}";
            CashSessionOpen = _bootstrap.Store.OpenCashSession is not null;
            CashStatusText = _bootstrap.Store.OpenCashSession is { } session
                ? $"{LocalizationManager.Instance.Get("Cash.SessionOpen")} · {session.DocumentNumber} · {Formatters.Money(session.ExpectedCashPaisa)}"
                : LocalizationManager.Instance.Get("Cash.SessionClosed");
        }
    }
}
