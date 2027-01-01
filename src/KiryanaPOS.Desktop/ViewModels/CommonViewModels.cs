using CommunityToolkit.Mvvm.ComponentModel;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Desktop.Localization;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record NavigationItem(string Key, string Glyph);

public sealed record CustomerOption(Guid? Id, string Name);

public static class DisplayText
{
    public static string Status(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return string.Empty;
        }

        return LocalizationManager.Instance.GetOrRaw("Status." + status, status);
    }

    public static string Customer(string? name) =>
        string.IsNullOrWhiteSpace(name) ? LocalizationManager.Instance.Get("WalkInCustomer") : name;

    public static string PriceType(string? priceType) =>
        string.IsNullOrWhiteSpace(priceType)
            ? string.Empty
            : LocalizationManager.Instance.GetOrRaw("PriceType." + priceType, priceType);

    public static string CategoryName(CategoryDto category, string? languageCode = null) =>
        LocalizedLookupName(category.Name, category.Translations, languageCode);

    public static string PaymentMethodName(PaymentMethodDto method, string? languageCode = null) =>
        LocalizedLookupName(method.Name, method.Translations, languageCode);

    private static string LocalizedLookupName(
        string fallback,
        IReadOnlyList<EntityTranslationDto>? translations,
        string? languageCode)
    {
        var language = languageCode ?? LocalizationManager.Instance.LanguageCode;
        var translation = translations?.FirstOrDefault(item =>
            item.IsActive
            && string.Equals(item.LanguageCode, language, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(item.Name));
        return translation?.Name ?? fallback;
    }

    public static string ProductName(ProductDto product, string? languageCode = null)
    {
        var language = languageCode ?? LocalizationManager.Instance.LanguageCode;
        var translation = product.Translations?.FirstOrDefault(item =>
            item.IsActive
            && string.Equals(item.LanguageCode, language, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(item.Name));
        return translation?.Name ?? product.Name;
    }

    public static bool ProductMatches(ProductDto product, string query)
    {
        if (query.Length == 0)
        {
            return true;
        }

        if (product.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || product.Sku.Contains(query, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return product.Translations?.Any(item => item.IsActive
            && (item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || (item.ShortName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                || (item.Keywords?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))) == true;
    }

    public static string Error(Exception exception)
    {
        if (exception is PosApiException apiException)
        {
            return LocalizationManager.Instance.GetError(apiException.Code, apiException.Detail);
        }

        return LocalizationManager.Instance.Get("Error.Generic");
    }
}

/// <summary>Shared busy/error/status handling for pages and independent page sections.</summary>
public abstract partial class OperationViewModel : ObservableObject
{
    private Func<string>? _errorSource;
    private Func<string>? _statusSource;

    protected OperationViewModel(ApiClient api)
    {
        Api = api;
    }

    protected ApiClient Api { get; }

    protected static LocalizationManager Loc => LocalizationManager.Instance;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    public bool IsNotBusy => !IsBusy;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string _statusMessage = string.Empty;

    public bool HasStatus => StatusMessage.Length > 0;

    protected virtual bool RefreshMessagesOnLanguageChange => true;

    protected void ClearMessages()
    {
        _errorSource = null;
        _statusSource = null;
        HasError = false;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
    }

    protected void ShowError(Exception exception)
    {
        _statusSource = null;
        StatusMessage = string.Empty;
        _errorSource = () => DisplayText.Error(exception);
        HasError = true;
        ErrorMessage = _errorSource();
    }

    protected void ShowErrorKey(string key, params object?[] arguments)
    {
        _statusSource = null;
        StatusMessage = string.Empty;
        _errorSource = () => Loc.Format(key, arguments);
        HasError = true;
        ErrorMessage = _errorSource();
    }

    protected void ShowStatusKey(string key, params object?[] arguments)
    {
        _errorSource = null;
        HasError = false;
        ErrorMessage = string.Empty;
        _statusSource = () => Loc.Format(key, arguments);
        StatusMessage = _statusSource();
    }

    protected async Task RunAsync(Func<Task> action, bool clearMessages = true)
    {
        if (IsBusy)
        {
            return;
        }

        if (clearMessages)
        {
            ClearMessages();
        }

        IsBusy = true;
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            ShowError(exception);
        }
        finally
        {
            IsBusy = false;
        }
    }

    protected void RefreshTransientMessages()
    {
        if (!RefreshMessagesOnLanguageChange)
        {
            return;
        }

        if (_errorSource is not null)
        {
            ErrorMessage = _errorSource();
        }

        if (_statusSource is not null)
        {
            StatusMessage = _statusSource();
        }
    }

    protected static PaymentMethodDto? FindDefaultCashPayment(IEnumerable<PaymentMethodDto> methods) =>
        methods.FirstOrDefault(item => item.IsCashDrawer) ?? methods.FirstOrDefault();
}

public abstract partial class PageViewModel : OperationViewModel
{
    protected PageViewModel(ApiClient api)
        : base(api)
    {
        LocalizationManager.Instance.LanguageChanged += HandleLanguageChanged;
    }

    public abstract string PageTitleKey { get; }

    public string PageTitle => Loc.Get(PageTitleKey);

    public event EventHandler? DataChanged;

    public virtual Task LoadAsync() => Task.CompletedTask;

    protected void NotifyDataChanged() => DataChanged?.Invoke(this, EventArgs.Empty);

    protected virtual void OnLanguageChanged()
    {
    }

    private void HandleLanguageChanged(object? sender, EventArgs e)
    {
        RefreshTransientMessages();
        OnPropertyChanged(nameof(PageTitle));
        OnLanguageChanged();
    }
}
