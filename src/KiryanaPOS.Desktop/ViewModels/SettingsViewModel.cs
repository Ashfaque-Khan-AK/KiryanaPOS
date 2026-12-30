using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public partial class SettingsViewModel : PageViewModel
{
    public SettingsViewModel(ApiClient api) : base(api) { }
    public override string PageTitleKey => "Settings.Title";
    public ObservableCollection<string> Languages { get; } = ["en", "ur", "sd"];
    public ObservableCollection<CatalogLabelDto> Categories { get; } = [];
    public ObservableCollection<CatalogLabelDto> Brands { get; } = [];
    public ObservableCollection<BackupHistoryDto> Backups { get; } = [];

    [ObservableProperty] private string _storeName = string.Empty;
    [ObservableProperty] private string _addressLine1 = string.Empty;
    [ObservableProperty] private string _addressLine2 = string.Empty;
    [ObservableProperty] private string _city = string.Empty;
    [ObservableProperty] private string _province = string.Empty;
    [ObservableProperty] private string _phone = string.Empty;
    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private string _languageCode = "en";
    [ObservableProperty] private string _receiptHeader = string.Empty;
    [ObservableProperty] private string _receiptFooter = string.Empty;
    [ObservableProperty] private string _newCategoryCode = string.Empty;
    [ObservableProperty] private string _newCategoryName = string.Empty;
    [ObservableProperty] private string _newBrandCode = string.Empty;
    [ObservableProperty] private string _newBrandName = string.Empty;
    [ObservableProperty] private BackupHistoryDto? _selectedBackup;
    [ObservableProperty] private string _backupStatus = string.Empty;

    public override Task LoadAsync() => RunAsync(async () =>
    {
        var values = await Api.GetStoreSettingsAsync();
        StoreName = values.StoreName; AddressLine1 = values.AddressLine1 ?? ""; AddressLine2 = values.AddressLine2 ?? "";
        City = values.City ?? ""; Province = values.Province ?? ""; Phone = values.Phone ?? ""; Email = values.Email ?? "";
        LanguageCode = values.DefaultLanguageCode; ReceiptHeader = values.ReceiptHeader; ReceiptFooter = values.ReceiptFooter;
        Categories.Clear(); foreach (var row in await Api.GetCategoriesAsync()) Categories.Add(row);
        Brands.Clear(); foreach (var row in await Api.GetBrandsAsync()) Brands.Add(row);
        await ReloadBackupsAsync();
    });

    [RelayCommand]
    private Task SaveStoreAsync() => RunAsync(async () =>
    {
        await Api.SaveStoreSettingsAsync(new SaveStoreSettingsRequest(StoreName, AddressLine1, AddressLine2, City, Province, Phone, Email, LanguageCode, ReceiptHeader, ReceiptFooter));
        Loc.SetLanguage(LanguageCode);
        ShowStatusKey("Settings.Saved");
        NotifyDataChanged();
    });

    [RelayCommand]
    private Task AddCategoryAsync() => RunAsync(async () =>
    {
        var row = await Api.SaveCategoryAsync(new SaveCatalogLabelRequest(null, NewCategoryCode, NewCategoryName, null));
        Categories.Add(row); NewCategoryCode = ""; NewCategoryName = ""; ShowStatusKey("Settings.Saved");
    });

    [RelayCommand]
    private Task AddBrandAsync() => RunAsync(async () =>
    {
        var row = await Api.SaveBrandAsync(new SaveCatalogLabelRequest(null, NewBrandCode, NewBrandName, null));
        Brands.Add(row); NewBrandCode = ""; NewBrandName = ""; ShowStatusKey("Settings.Saved");
    });

    [RelayCommand]
    private Task CreateBackupAsync() => RunAsync(async () =>
    {
        var backup = await Api.CreateBackupAsync();
        BackupStatus = $"{backup.FileName} · {backup.Status} · {backup.SizeBytes:N0} bytes";
        await ReloadBackupsAsync();
        SelectedBackup = Backups.FirstOrDefault(item => item.Id == backup.Id);
    });

    [RelayCommand]
    private Task RestoreBackupAsync() => RunAsync(async () =>
    {
        if (SelectedBackup is null) return;
        var backup = SelectedBackup;
        var result = await Api.RestoreBackupAsync(backup.Id);
        BackupStatus = $"Restored {result.FileName}; safety copy {result.PreRestoreBackup.FileName}";
        await ReloadBackupsAsync();
    });

    private async Task ReloadBackupsAsync()
    {
        var selectedId = SelectedBackup?.Id;
        Backups.Clear();
        foreach (var backup in await Api.GetBackupsAsync()) Backups.Add(backup);
        SelectedBackup = Backups.FirstOrDefault(item => item.Id == selectedId);
    }
}
