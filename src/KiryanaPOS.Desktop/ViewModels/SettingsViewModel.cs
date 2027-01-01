using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Printing;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Contracts.System;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record DeviceRow(
    Guid Id,
    string Name,
    string DeviceCode,
    string TypeText,
    string StatusText,
    string FingerprintText,
    bool IsActive);

public sealed record NotificationListRow(
    Guid Id,
    string Title,
    string Body,
    string TimeText,
    string StatusText,
    bool IsUnread);

public sealed record PrintJobRow(
    string DocumentType,
    string DocumentNumber,
    string StatusText,
    string CopiesText,
    string PrinterText,
    string TimeText);

public sealed record LocalizationResourceRow(
    Guid Id,
    string LanguageCode,
    string ResourceKey,
    string Value,
    string? Description,
    string Summary,
    bool IsActive);

public partial class SettingsViewModel : PageViewModel
{
    public SettingsViewModel(ApiClient api) : base(api) { }
    public override string PageTitleKey => "Settings.Title";
    public ObservableCollection<string> Languages { get; } = ["en", "ur", "sd"];
    public ObservableCollection<string> DocumentTypes { get; } = ["SaleReceipt", "SaleReturnReceipt", "PurchaseReceipt", "PaymentReceipt"];
    public ObservableCollection<string> PaperWidths { get; } = ["58", "80"];
    public ObservableCollection<CatalogLabelDto> Categories { get; } = [];
    public ObservableCollection<CatalogLabelDto> Brands { get; } = [];
    public ObservableCollection<BackupHistoryDto> Backups { get; } = [];
    public ObservableCollection<ReceiptTemplateDto> Templates { get; } = [];
    public ObservableCollection<PrintJobRow> PrintJobs { get; } = [];
    public ObservableCollection<string> PrintStatuses { get; } = ["Pending", "Printing", "Printed", "Failed", "Cancelled"];
    public ObservableCollection<DeviceRow> Devices { get; } = [];
    public ObservableCollection<string> DeviceTypes { get; } = ["Desktop", "Mobile", "Printer"];
    public ObservableCollection<NotificationListRow> Notifications { get; } = [];
    public ObservableCollection<LocalizationResourceRow> LocalizationResources { get; } = [];

    [ObservableProperty] private DeviceRow? _selectedDevice;
    [ObservableProperty] private NotificationListRow? _selectedNotification;
    [ObservableProperty] private LocalizationResourceRow? _selectedLocalizationResource;
    [ObservableProperty] private string _localizationLanguageCode = "en";
    [ObservableProperty] private string _localizationKey = string.Empty;
    [ObservableProperty] private string _localizationValue = string.Empty;
    [ObservableProperty] private string _localizationDescription = string.Empty;
    [ObservableProperty] private bool _localizationIsActive = true;
    [ObservableProperty] private string _newDeviceName = string.Empty;
    [ObservableProperty] private string _newDeviceCode = string.Empty;
    [ObservableProperty] private string _newDeviceType = "Desktop";
    [ObservableProperty] private bool _newDeviceTrusted = true;
    [ObservableProperty] private string _notificationSubject = string.Empty;
    [ObservableProperty] private string _notificationBody = string.Empty;
    [ObservableProperty] private string _notificationStatus = string.Empty;

    [ObservableProperty] private BackupPolicyDto? _backupPolicy;
    [ObservableProperty] private string _backupPolicySummary = string.Empty;
    [ObservableProperty] private string _backupEncryptionText = string.Empty;
    [ObservableProperty] private ReceiptTemplateDto? _selectedTemplate;
    [ObservableProperty] private Guid? _editingTemplateId;
    [ObservableProperty] private string _templateCode = string.Empty;
    [ObservableProperty] private string _templateName = string.Empty;
    [ObservableProperty] private string _templateDocumentType = "SaleReceipt";
    [ObservableProperty] private string _templateLanguageCode = "en";
    [ObservableProperty] private string _templatePaperWidth = "80";
    [ObservableProperty] private string _templateBody = string.Empty;
    [ObservableProperty] private string _templateHeader = string.Empty;
    [ObservableProperty] private string _templateFooter = string.Empty;
    [ObservableProperty] private bool _templateIsDefault;
    [ObservableProperty] private bool _templateIsActive = true;
    [ObservableProperty] private string _templateEditorTitle = string.Empty;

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
        await ReloadBackupPolicyAsync();
        await ReloadTemplatesAsync();
        await ReloadPrintJobsAsync();
        await ReloadDevicesAsync();
        await ReloadNotificationsAsync();
        await ReloadLocalizedResourcesAsync();
        ResetTemplateEditor();
        InitializeDeviceDefaults();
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
        BackupStatus = $"{backup.FileName} · {backup.Status} · {backup.SizeBytes:N0} bytes"
            + (backup.IsEncrypted ? $" · {Loc.Get("Settings.Encrypted")}" : string.Empty);
        await ReloadBackupsAsync();
        SelectedBackup = Backups.FirstOrDefault(item => item.Id == backup.Id);
    });

    [RelayCommand]
    private void NewTemplate() => ResetTemplateEditor();

    partial void OnSelectedTemplateChanged(ReceiptTemplateDto? value)
    {
        if (value is null)
        {
            return;
        }

        EditingTemplateId = value.Id;
        TemplateCode = value.Code;
        TemplateName = value.Name;
        TemplateDocumentType = value.DocumentType;
        TemplateLanguageCode = value.LanguageCode;
        TemplatePaperWidth = value.PaperWidthMm.ToString(System.Globalization.CultureInfo.InvariantCulture);
        TemplateBody = value.TemplateBody;
        TemplateHeader = value.HeaderText ?? string.Empty;
        TemplateFooter = value.FooterText ?? string.Empty;
        TemplateIsDefault = value.IsDefault;
        TemplateIsActive = value.IsActive;
        TemplateEditorTitle = Loc.Format("Settings.EditingTemplate", value.Name);
    }

    [RelayCommand]
    private Task SaveTemplateAsync() => RunAsync(async () =>
    {
        if (!int.TryParse(TemplatePaperWidth, out var width) || width is not (58 or 80))
        {
            ShowErrorKey("Validation.PaperWidthInvalid");
            return;
        }

        var body = string.IsNullOrWhiteSpace(TemplateBody) ? "{}" : TemplateBody.Trim();
        var saved = await Api.SaveReceiptTemplateAsync(new SaveReceiptTemplateRequest(
            EditingTemplateId,
            TemplateCode,
            TemplateName,
            TemplateDocumentType,
            TemplateLanguageCode,
            width,
            body,
            string.IsNullOrWhiteSpace(TemplateHeader) ? null : TemplateHeader,
            string.IsNullOrWhiteSpace(TemplateFooter) ? null : TemplateFooter,
            TemplateIsDefault,
            TemplateIsActive));
        ShowStatusKey("Settings.TemplateSaved", saved.Name);
        await ReloadTemplatesAsync();
        SelectedTemplate = Templates.FirstOrDefault(item => item.Id == saved.Id);
        EditingTemplateId = saved.Id;
        TemplateEditorTitle = Loc.Format("Settings.EditingTemplate", saved.Name);
    });

    [RelayCommand]
    private Task DeleteTemplateAsync() => RunAsync(async () =>
    {
        if (EditingTemplateId is not Guid id)
        {
            return;
        }

        await Api.DeleteReceiptTemplateAsync(id);
        ShowStatusKey("Settings.TemplateDeleted");
        await ReloadTemplatesAsync();
        ResetTemplateEditor();
    });

    [RelayCommand]
    private Task RefreshPrintJobsAsync() => RunAsync(ReloadPrintJobsAsync);

    [RelayCommand]
    private Task RefreshDevicesAsync() => RunAsync(ReloadDevicesAsync);

    [RelayCommand]
    private Task RegisterDeviceAsync() => RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(NewDeviceName) || string.IsNullOrWhiteSpace(NewDeviceCode))
        {
            ShowErrorKey("Validation.DeviceRequired");
            return;
        }

        var device = await Api.RegisterDeviceAsync(new RegisterDeviceRequest(
            NewDeviceCode.Trim(),
            NewDeviceName.Trim(),
            ComputeCurrentMachineFingerprint(),
            NewDeviceType,
            RuntimeInformation.OSDescription,
            typeof(App).Assembly.GetName().Version?.ToString(),
            NewDeviceTrusted,
            null));
        ShowStatusKey("Settings.DeviceRegistered", device.Name);
        await ReloadDevicesAsync();
    });

    [RelayCommand]
    private Task RevokeDeviceAsync() => RunAsync(async () =>
    {
        if (SelectedDevice is null)
        {
            return;
        }

        var revoked = await Api.RevokeDeviceAsync(SelectedDevice.Id);
        ShowStatusKey("Settings.DeviceRevokedStatus", revoked.Name);
        await ReloadDevicesAsync();
    });

    [RelayCommand]
    private Task RefreshNotificationsAsync() => RunAsync(ReloadNotificationsAsync);

    [RelayCommand]
    private Task CreateNotificationAsync() => RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(NotificationBody))
        {
            ShowErrorKey("Validation.NotificationBodyRequired");
            return;
        }

        await Api.CreateNotificationAsync(new CreateNotificationRequest(
            string.IsNullOrWhiteSpace(Environment.UserName) ? "operator" : Environment.UserName,
            NotificationBody.Trim(),
            string.IsNullOrWhiteSpace(NotificationSubject) ? null : NotificationSubject.Trim(),
            "MANUAL",
            "InApp"));
        NotificationSubject = string.Empty;
        NotificationBody = string.Empty;
        NotificationStatus = Loc.Get("Settings.NotificationCreated");
        await ReloadNotificationsAsync();
    });

    [RelayCommand]
    private Task MarkNotificationReadAsync() => RunAsync(async () =>
    {
        if (SelectedNotification is null)
        {
            return;
        }

        await Api.MarkNotificationReadAsync(SelectedNotification.Id);
        await ReloadNotificationsAsync();
    });

    partial void OnSelectedLocalizationResourceChanged(LocalizationResourceRow? value)
    {
        if (value is null)
        {
            return;
        }

        LocalizationLanguageCode = value.LanguageCode;
        LocalizationKey = value.ResourceKey;
        LocalizationValue = value.Value;
        LocalizationDescription = value.Description ?? string.Empty;
        LocalizationIsActive = value.IsActive;
    }

    [RelayCommand]
    private void NewLocalizationResource()
    {
        SelectedLocalizationResource = null;
        LocalizationLanguageCode = "en";
        LocalizationKey = string.Empty;
        LocalizationValue = string.Empty;
        LocalizationDescription = string.Empty;
        LocalizationIsActive = true;
    }

    [RelayCommand]
    private Task RefreshLocalizationResourcesAsync() => RunAsync(ReloadLocalizedResourcesAsync);

    [RelayCommand]
    private Task SaveLocalizationResourceAsync() => RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(LocalizationLanguageCode)
            || string.IsNullOrWhiteSpace(LocalizationKey)
            || string.IsNullOrWhiteSpace(LocalizationValue))
        {
            ShowErrorKey("Validation.LocalizationRequired");
            return;
        }

        var saved = await Api.SaveLocalizedResourceAsync(new SaveLocalizedResourceRequest(
            LocalizationLanguageCode,
            "Common",
            LocalizationKey.Trim(),
            LocalizationValue.Trim(),
            string.IsNullOrWhiteSpace(LocalizationDescription) ? null : LocalizationDescription.Trim(),
            LocalizationIsActive));
        Loc.ApplyOverrides(await Api.GetActiveLocalizedResourcesAsync());
        ShowStatusKey("Settings.LocalizationSaved", saved.ResourceKey);
        await ReloadLocalizedResourcesAsync();
        SelectedLocalizationResource = LocalizationResources.FirstOrDefault(item => item.Id == saved.Id);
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

    private async Task ReloadBackupPolicyAsync()
    {
        var policy = await Api.GetBackupPolicyAsync();
        BackupPolicy = policy;
        BackupPolicySummary = Loc.Format(
            "Settings.BackupPolicySummary",
            policy.ScheduleEnabled ? Loc.Format("Settings.ScheduleOn", policy.ScheduleIntervalMinutes) : Loc.Get("Settings.ScheduleOff"),
            policy.RetentionDays,
            policy.RetentionCount);
        BackupEncryptionText = policy.EncryptionEnabled ? Loc.Get("Settings.EncryptionOn") : Loc.Get("Settings.EncryptionOff");
    }

    private async Task ReloadTemplatesAsync()
    {
        var selectedId = SelectedTemplate?.Id;
        Templates.Clear();
        foreach (var template in await Api.GetReceiptTemplatesAsync()) Templates.Add(template);
        SelectedTemplate = Templates.FirstOrDefault(item => item.Id == selectedId);
    }

    private async Task ReloadPrintJobsAsync()
    {
        PrintJobs.Clear();
        foreach (var job in await Api.GetPrintJobsAsync(limit: 50))
        {
            PrintJobs.Add(new PrintJobRow(
                job.DocumentType,
                job.DocumentNumber,
                DisplayText.Status(job.Status),
                $"x{job.Copies}",
                job.PrinterName ?? string.Empty,
                Formatters.DateTime(job.CreatedAtUtc)));
        }
    }

    private async Task ReloadDevicesAsync()
    {
        var selectedId = SelectedDevice?.Id;
        Devices.Clear();
        foreach (var device in await Api.GetDevicesAsync())
        {
            var status = device.IsActive
                ? (device.IsTrusted ? Loc.Get("Settings.DeviceActiveTrusted") : Loc.Get("Settings.DeviceActiveUntrusted"))
                : Loc.Get("Settings.DeviceRevoked");
            Devices.Add(new DeviceRow(
                device.Id,
                device.Name,
                device.DeviceCode,
                device.DeviceType,
                status,
                device.MachineFingerprintHash.Length > 16
                    ? device.MachineFingerprintHash[..16] + "…"
                    : device.MachineFingerprintHash,
                device.IsActive));
        }

        SelectedDevice = Devices.FirstOrDefault(item => item.Id == selectedId);
    }

    private async Task ReloadNotificationsAsync()
    {
        var selectedId = SelectedNotification?.Id;
        var unreadBefore = Notifications.Count(item => item.IsUnread);
        Notifications.Clear();
        foreach (var item in await Api.GetNotificationsAsync(limit: 50))
        {
            Notifications.Add(new NotificationListRow(
                item.Id,
                item.Subject ?? item.TemplateCode ?? Loc.Get("Settings.NotificationDefaultTitle"),
                item.Body,
                Formatters.DateTime(item.CreatedAtUtc),
                item.Status == "Read" ? Loc.Get("Settings.NotificationRead") : Loc.Get("Settings.NotificationUnread"),
                item.Status != "Read"));
        }

        SelectedNotification = Notifications.FirstOrDefault(item => item.Id == selectedId);
        if (Notifications.Count != unreadBefore && Notifications.All(item => !item.IsUnread))
        {
            SelectedNotification = null;
        }
    }

    private async Task ReloadLocalizedResourcesAsync()
    {
        var selectedId = SelectedLocalizationResource?.Id;
        LocalizationResources.Clear();
        foreach (var item in await Api.GetLocalizedResourcesAsync())
        {
            var status = item.IsActive ? Loc.Get("Common.Active") : Loc.Get("Common.Inactive");
            LocalizationResources.Add(new LocalizationResourceRow(
                item.Id,
                item.LanguageCode,
                item.ResourceKey,
                item.Value,
                item.Description,
                $"{item.LanguageCode.ToUpperInvariant()} · {item.ResourceKey} · {status} · {item.Value}",
                item.IsActive));
        }

        SelectedLocalizationResource = LocalizationResources.FirstOrDefault(item => item.Id == selectedId);
    }

    private void InitializeDeviceDefaults()
    {
        if (Devices.Any(item => item.DeviceCode == SanitizeDeviceCode(Environment.MachineName) && item.IsActive))
        {
            return;
        }

        NewDeviceName = Environment.MachineName;
        NewDeviceCode = SanitizeDeviceCode(Environment.MachineName);
        NewDeviceType = "Desktop";
        NewDeviceTrusted = true;
    }

    private static string SanitizeDeviceCode(string value)
    {
        var cleaned = new string(value.ToUpperInvariant().Where(character => char.IsLetterOrDigit(character) || character is '-' or '_').Take(32).ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "DESKTOP" : cleaned;
    }

    private static string ComputeCurrentMachineFingerprint()
    {
        var raw = $"{Environment.MachineName}|{RuntimeInformation.OSDescription}|{Environment.OSVersion.Version}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    }

    private void ResetTemplateEditor()
    {
        SelectedTemplate = null;
        EditingTemplateId = null;
        TemplateCode = string.Empty;
        TemplateName = string.Empty;
        TemplateDocumentType = "SaleReceipt";
        TemplateLanguageCode = LanguageCode;
        TemplatePaperWidth = "80";
        TemplateBody = "{\"body\":\"<html><body><h2>{{StoreName}}</h2><div>{{DocumentNumber}}</div><table><tbody>{{Items}}</tbody></table><div>Total: {{GrandTotal}}</div><div>{{FooterText}}</div></body></html>\"}";
        TemplateHeader = string.Empty;
        TemplateFooter = string.Empty;
        TemplateIsDefault = false;
        TemplateIsActive = true;
        TemplateEditorTitle = Loc.Get("Settings.NewTemplate");
    }
}
