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
    private bool _hasAppliedStoreLanguage;

    [ObservableProperty]
    private LanguageOption _selectedLanguage;

    [ObservableProperty]
    private NavigationItem? _selectedNavigationItem;

    [ObservableProperty]
    private PageViewModel? _currentPage;

    [ObservableProperty]
    private FlowDirection _flowDirection = FlowDirection.LeftToRight;

    [ObservableProperty]
    private FontFamily _fontFamily = FontFamily.Default;

    [ObservableProperty]
    private string _storeName = string.Empty;

    [ObservableProperty]
    private string _businessDateText = string.Empty;

    [ObservableProperty]
    private string _cashStatusText = string.Empty;

    [ObservableProperty]
    private bool _cashSessionOpen;

    [ObservableProperty]
    private bool _isAuthenticated;

    [ObservableProperty]
    private bool _isAuthenticationScreenVisible = true;

    [ObservableProperty]
    private bool _isSetupRequired;

    [ObservableProperty]
    private bool _isAuthenticationBusy;

    [ObservableProperty]
    private string _authUserName = "owner";

    [ObservableProperty]
    private string _authFullName = string.Empty;

    [ObservableProperty]
    private string _authPassword = string.Empty;

    [ObservableProperty]
    private string _authError = string.Empty;

    [ObservableProperty]
    private string _signedInName = string.Empty;

    [ObservableProperty]
    private string _signedInRole = string.Empty;

    [ObservableProperty]
    private bool _isPasswordChangeVisible;

    [ObservableProperty]
    private string _currentPassword = string.Empty;

    [ObservableProperty]
    private string _newPassword = string.Empty;

    [ObservableProperty]
    private string _passwordChangeError = string.Empty;

    public string AuthTitle => LocalizationManager.Instance.Get(IsSetupRequired ? "Auth.TitleSetup" : "Auth.TitleLogin");

    public string AuthActionLabel => LocalizationManager.Instance.Get(IsSetupRequired ? "Auth.SetupButton" : "Auth.LoginButton");

    public string SignOutLabel => LocalizationManager.Instance.Get("Auth.SignOut");

    public string AuthUserNameLabel => LocalizationManager.Instance.Get("Auth.UserName");

    public string AuthFullNameLabel => LocalizationManager.Instance.Get("Auth.FullName");

    public string AuthPasswordLabel => LocalizationManager.Instance.Get("Auth.Password");

    public string AuthFirstRunNote => LocalizationManager.Instance.Get("Auth.FirstRunNote");

    public string ChangePasswordLabel => LocalizationManager.Instance.Get("Auth.ChangePassword");

    public string CurrentPasswordLabel => LocalizationManager.Instance.Get("Auth.CurrentPassword");

    public string NewPasswordLabel => LocalizationManager.Instance.Get("Auth.NewPassword");

    public string CancelLabel => LocalizationManager.Instance.Get("Common.Cancel");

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
        _fontFamily = localization.CurrentFontFamily;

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
        _ = InitializeAuthenticationAsync();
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
            "NavSettings" => new SettingsViewModel(_api),
            "NavInventory" => new InventoryViewModel(_api),
            "NavUsers" => new UsersViewModel(_api),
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
        if (!IsAuthenticated) return;
        var page = GetOrCreatePage(item);
        CurrentPage = page;
        await Task.WhenAll(page.LoadAsync(), RefreshShellAsync());
    }

    [RelayCommand]
    private async Task AuthenticateAsync()
    {
        if (IsAuthenticationBusy) return;
        IsAuthenticationBusy = true;
        AuthError = string.Empty;
        try
        {
            if (IsSetupRequired)
            {
                await _api.SetupOwnerAsync(new KiryanaPOS.Contracts.Setup.OwnerSetupRequest(AuthUserName, AuthFullName, AuthPassword));
            }
            var login = await _api.LoginAsync(new KiryanaPOS.Contracts.Setup.LoginRequest(AuthUserName, AuthPassword));
            _api.SetAccessToken(login.AccessToken);
            SignedInName = login.FullName;
            SignedInRole = login.Role;
            try
            {
                var overrides = await _api.GetActiveLocalizedResourcesAsync();
                LocalizationManager.Instance.ApplyOverrides(overrides);
            }
            catch (PosApiException)
            {
                LocalizationManager.Instance.ApplyOverrides([]);
            }
            if (login.Role == "Owner")
            {
                if (NavigationItems.All(x => x.Key != "NavUsers")) NavigationItems.Add(new NavigationItem("NavUsers", "🔐"));
                if (NavigationItems.All(x => x.Key != "NavSettings")) NavigationItems.Add(new NavigationItem("NavSettings", "⚙"));
                if (NavigationItems.All(x => x.Key != "NavInventory")) NavigationItems.Add(new NavigationItem("NavInventory", "📦"));
            }
            if (login.Role != "Owner")
            {
                foreach (var key in new[] { "NavDashboard", "NavPurchases", "NavSales", "NavParties", "NavReports" })
                {
                    var item = NavigationItems.SingleOrDefault(x => x.Key == key);
                    if (item is not null) NavigationItems.Remove(item);
                }
                SelectedNavigationItem = NavigationItems.Single(x => x.Key == "NavPos");
            }
            IsAuthenticated = true;
            IsAuthenticationScreenVisible = false;
            AuthPassword = string.Empty;
            await ActivateAsync(SelectedNavigationItem ?? NavigationItems[0]);
        }
        catch (Exception exception)
        {
            AuthError = DisplayText.Error(exception);
        }
        finally
        {
            IsAuthenticationBusy = false;
            OnPropertyChanged(nameof(AuthTitle));
            OnPropertyChanged(nameof(AuthActionLabel));
        }
    }

    [RelayCommand]
    private async Task SignOutAsync()
    {
        try { await _api.LogoutAsync(); }
        catch (PosApiException) { }
        _api.SetAccessToken(null);
        LocalizationManager.Instance.ApplyOverrides([]);
        IsAuthenticated = false;
        SignedInRole = string.Empty;
        NavigationItems.Clear();
        NavigationItems.Add(new NavigationItem("NavDashboard", "▦"));
        NavigationItems.Add(new NavigationItem("NavPos", "🛒"));
        NavigationItems.Add(new NavigationItem("NavProducts", "📦"));
        NavigationItems.Add(new NavigationItem("NavPurchases", "🚚"));
        NavigationItems.Add(new NavigationItem("NavSales", "🧾"));
        NavigationItems.Add(new NavigationItem("NavParties", "👥"));
        NavigationItems.Add(new NavigationItem("NavCash", "💵"));
        NavigationItems.Add(new NavigationItem("NavReports", "📊"));
        SelectedNavigationItem = NavigationItems[0];
        IsAuthenticationScreenVisible = true;
        AuthPassword = string.Empty;
        AuthError = string.Empty;
    }

    [RelayCommand]
    private void ShowPasswordChange() => IsPasswordChangeVisible = true;

    [RelayCommand]
    private void CancelPasswordChange()
    {
        IsPasswordChangeVisible = false;
        CurrentPassword = string.Empty;
        NewPassword = string.Empty;
        PasswordChangeError = string.Empty;
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        PasswordChangeError = string.Empty;
        try
        {
            await _api.ChangePasswordAsync(new KiryanaPOS.Contracts.Setup.ChangePasswordRequest(CurrentPassword, NewPassword));
            var login = await _api.LoginAsync(new KiryanaPOS.Contracts.Setup.LoginRequest(AuthUserName, NewPassword));
            _api.SetAccessToken(login.AccessToken);
            IsPasswordChangeVisible = false;
            CurrentPassword = string.Empty;
            NewPassword = string.Empty;
        }
        catch (Exception exception)
        {
            PasswordChangeError = DisplayText.Error(exception);
        }
    }

    private async Task InitializeAuthenticationAsync()
    {
        try
        {
            var status = await _api.GetAuthSetupStatusAsync();
            IsSetupRequired = status.IsOwnerSetupRequired;
            HasConnectionError = false;
        }
        catch (Exception exception)
        {
            HasConnectionError = true;
            ConnectionError = DisplayText.Error(exception);
            AuthError = ConnectionError;
        }
        OnPropertyChanged(nameof(AuthTitle));
        OnPropertyChanged(nameof(AuthActionLabel));
    }

    private async Task RefreshShellAsync()
    {
        try
        {
            _bootstrap = await _api.GetBootstrapAsync();
            if (!_hasAppliedStoreLanguage)
            {
                var storeLanguage = Languages.FirstOrDefault(language => language.Code == _bootstrap.Store.DefaultLanguageCode);
                if (storeLanguage is not null && SelectedLanguage.Code != storeLanguage.Code)
                    LocalizationManager.Instance.SetLanguage(storeLanguage.Code);
                _hasAppliedStoreLanguage = true;
            }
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
        FontFamily = LocalizationManager.Instance.CurrentFontFamily;
        var activeLanguage = LocalizationManager.Instance.CurrentLanguage;
        if (SelectedLanguage.Code != activeLanguage.Code) SelectedLanguage = activeLanguage;
        OnPropertyChanged(nameof(AppTitle));
        OnPropertyChanged(nameof(LanguageLabel));
        OnPropertyChanged(nameof(CashLabel));
        OnPropertyChanged(nameof(OfflineLabel));
        OnPropertyChanged(nameof(RetryLabel));
        OnPropertyChanged(nameof(ConnectionErrorTitle));
        OnPropertyChanged(nameof(AuthTitle));
        OnPropertyChanged(nameof(AuthActionLabel));
        OnPropertyChanged(nameof(SignOutLabel));
        OnPropertyChanged(nameof(AuthUserNameLabel));
        OnPropertyChanged(nameof(AuthFullNameLabel));
        OnPropertyChanged(nameof(AuthPasswordLabel));
        OnPropertyChanged(nameof(AuthFirstRunNote));
        OnPropertyChanged(nameof(ChangePasswordLabel));
        OnPropertyChanged(nameof(CurrentPasswordLabel));
        OnPropertyChanged(nameof(NewPasswordLabel));
        OnPropertyChanged(nameof(CancelLabel));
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
