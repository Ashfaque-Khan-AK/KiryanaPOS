using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Finance;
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

public sealed record AccountParentOption(Guid? Id, string Label);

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
    public ObservableCollection<PaymentMethodDto> PaymentMethods { get; } = [];
    public ObservableCollection<AccountDto> Accounts { get; } = [];
    public ObservableCollection<AccountParentOption> AccountParents { get; } = [];
    public ObservableCollection<FiscalPeriodDto> FiscalPeriods { get; } = [];
    public ObservableCollection<string> AccountTypes { get; } = ["Asset", "Liability", "Equity", "Income", "Expense"];
    public ObservableCollection<string> NormalBalances { get; } = ["Debit", "Credit"];

    [ObservableProperty] private DeviceRow? _selectedDevice;
    [ObservableProperty] private CatalogLabelDto? _selectedCategoryTranslation;
    [ObservableProperty] private PaymentMethodDto? _selectedPaymentMethodTranslation;
    [ObservableProperty] private string _lookupTranslationLanguage = "ur";
    [ObservableProperty] private string _lookupTranslationName = string.Empty;
    [ObservableProperty] private bool _lookupTranslationIsActive = true;
    [ObservableProperty] private AccountDto? _selectedAccount;
    [ObservableProperty] private AccountParentOption? _selectedAccountParent;
    [ObservableProperty] private Guid? _editingAccountId;
    [ObservableProperty] private string _accountCode = string.Empty;
    [ObservableProperty] private string _accountName = string.Empty;
    [ObservableProperty] private string _accountType = "Asset";
    [ObservableProperty] private string _accountNormalBalance = "Debit";
    [ObservableProperty] private string _accountDescription = string.Empty;
    [ObservableProperty] private bool _accountIsActive = true;
    [ObservableProperty] private string _accountEditorTitle = string.Empty;
    [ObservableProperty] private FiscalPeriodDto? _selectedFiscalPeriod;
    [ObservableProperty] private Guid? _editingFiscalPeriodId;
    [ObservableProperty] private string _fiscalPeriodName = string.Empty;
    [ObservableProperty] private string _fiscalStartDate = string.Empty;
    [ObservableProperty] private string _fiscalEndDate = string.Empty;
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
        await ReloadLookupDataAsync();
        await ReloadFinanceAsync();
        ResetTemplateEditor();
        ResetAccountEditor();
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

    partial void OnSelectedCategoryTranslationChanged(CatalogLabelDto? value)
    {
        if (value is null)
        {
            return;
        }

        SelectedPaymentMethodTranslation = null;
        _ = RunAsync(async () => ApplyLookupTranslation(
            await Api.GetCategoryTranslationsAsync(value.Id)));
    }

    partial void OnSelectedPaymentMethodTranslationChanged(PaymentMethodDto? value)
    {
        if (value is null)
        {
            return;
        }

        SelectedCategoryTranslation = null;
        _ = RunAsync(async () => ApplyLookupTranslation(
            await Api.GetPaymentMethodTranslationsAsync(value.Id)));
    }

    partial void OnLookupTranslationLanguageChanged(string value)
    {
        var categoryId = SelectedCategoryTranslation?.Id;
        var paymentMethodId = SelectedPaymentMethodTranslation?.Id;
        if (categoryId is null && paymentMethodId is null)
        {
            return;
        }

        _ = RunAsync(async () =>
        {
            if (categoryId is { } selectedCategoryId)
            {
                ApplyLookupTranslation(await Api.GetCategoryTranslationsAsync(selectedCategoryId));
            }
            else if (paymentMethodId is { } selectedPaymentMethodId)
            {
                ApplyLookupTranslation(await Api.GetPaymentMethodTranslationsAsync(selectedPaymentMethodId));
            }
        });
    }

    private void ApplyLookupTranslation(IReadOnlyList<EntityTranslationDto> translations)
    {
        var existing = translations.FirstOrDefault(item =>
            string.Equals(item.LanguageCode, LookupTranslationLanguage, StringComparison.OrdinalIgnoreCase));
        LookupTranslationName = existing?.Name ?? string.Empty;
        LookupTranslationIsActive = existing?.IsActive ?? true;
    }

    [RelayCommand]
    private Task SaveCategoryTranslationAsync() => RunAsync(async () =>
    {
        if (SelectedCategoryTranslation is null || string.IsNullOrWhiteSpace(LookupTranslationName))
        {
            ShowErrorKey("Validation.LocalizationRequired");
            return;
        }

        var saved = await Api.SaveCategoryTranslationAsync(
            SelectedCategoryTranslation.Id,
            new SaveEntityTranslationRequest(LookupTranslationLanguage, LookupTranslationName.Trim(), LookupTranslationIsActive));
        ShowStatusKey("Settings.LookupTranslationSaved", SelectedCategoryTranslation.Name, saved.LanguageCode);
    });

    [RelayCommand]
    private Task SavePaymentMethodTranslationAsync() => RunAsync(async () =>
    {
        if (SelectedPaymentMethodTranslation is null || string.IsNullOrWhiteSpace(LookupTranslationName))
        {
            ShowErrorKey("Validation.LocalizationRequired");
            return;
        }

        var saved = await Api.SavePaymentMethodTranslationAsync(
            SelectedPaymentMethodTranslation.Id,
            new SaveEntityTranslationRequest(LookupTranslationLanguage, LookupTranslationName.Trim(), LookupTranslationIsActive));
        ShowStatusKey("Settings.LookupTranslationSaved", SelectedPaymentMethodTranslation.Name, saved.LanguageCode);
    });

    partial void OnSelectedAccountChanged(AccountDto? value)
    {
        if (value is null)
        {
            return;
        }

        EditingAccountId = value.Id;
        SelectedAccountParent = AccountParents.FirstOrDefault(item => item.Id == value.ParentAccountId)
            ?? AccountParents.FirstOrDefault();
        AccountCode = value.Code;
        AccountName = value.Name;
        AccountType = value.AccountType;
        AccountNormalBalance = value.NormalBalance;
        AccountDescription = value.Description ?? string.Empty;
        AccountIsActive = value.IsActive;
        AccountEditorTitle = Loc.Format("Settings.EditingAccount", value.Code);
    }

    [RelayCommand]
    private void NewAccount() => ResetAccountEditor();

    [RelayCommand]
    private Task SaveAccountAsync() => RunAsync(async () =>
    {
        var saved = await Api.SaveAccountAsync(new SaveAccountRequest(
            EditingAccountId,
            AccountCode.Trim(),
            AccountName.Trim(),
            AccountType,
            AccountNormalBalance,
            SelectedAccountParent?.Id,
            string.IsNullOrWhiteSpace(AccountDescription) ? null : AccountDescription.Trim(),
            AccountIsActive));
        ShowStatusKey("Settings.AccountSaved", saved.Code);
        await ReloadFinanceAsync();
        SelectedAccount = Accounts.FirstOrDefault(item => item.Id == saved.Id);
    });

    partial void OnSelectedFiscalPeriodChanged(FiscalPeriodDto? value)
    {
        if (value is null)
        {
            return;
        }

        EditingFiscalPeriodId = value.Id;
        FiscalPeriodName = value.Name;
        FiscalStartDate = value.StartDate;
        FiscalEndDate = value.EndDate;
    }

    [RelayCommand]
    private void NewFiscalPeriod()
    {
        SelectedFiscalPeriod = null;
        EditingFiscalPeriodId = null;
        FiscalPeriodName = string.Empty;
        FiscalStartDate = string.Empty;
        FiscalEndDate = string.Empty;
    }

    [RelayCommand]
    private Task SaveFiscalPeriodAsync() => RunAsync(async () =>
    {
        var saved = await Api.SaveFiscalPeriodAsync(new SaveFiscalPeriodRequest(
            EditingFiscalPeriodId,
            FiscalPeriodName.Trim(),
            FiscalStartDate.Trim(),
            FiscalEndDate.Trim()));
        ShowStatusKey("Settings.FiscalPeriodSaved", saved.Name);
        await ReloadFinanceAsync();
        SelectedFiscalPeriod = FiscalPeriods.FirstOrDefault(item => item.Id == saved.Id);
    });

    [RelayCommand]
    private Task CloseFiscalPeriodAsync() => RunAsync(async () =>
    {
        if (SelectedFiscalPeriod is null)
        {
            return;
        }

        var saved = await Api.CloseFiscalPeriodAsync(SelectedFiscalPeriod.Id);
        ShowStatusKey("Settings.FiscalPeriodClosed", saved.Name);
        await ReloadFinanceAsync();
    });

    [RelayCommand]
    private Task ReopenFiscalPeriodAsync() => RunAsync(async () =>
    {
        if (SelectedFiscalPeriod is null)
        {
            return;
        }

        var saved = await Api.ReopenFiscalPeriodAsync(SelectedFiscalPeriod.Id);
        ShowStatusKey("Settings.FiscalPeriodReopened", saved.Name);
        await ReloadFinanceAsync();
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

    private async Task ReloadLookupDataAsync()
    {
        var selectedPaymentId = SelectedPaymentMethodTranslation?.Id;
        var bootstrap = await Api.GetBootstrapAsync();
        PaymentMethods.Clear();
        foreach (var method in bootstrap.PaymentMethods) PaymentMethods.Add(method);
        SelectedPaymentMethodTranslation = PaymentMethods.FirstOrDefault(item => item.Id == selectedPaymentId);
    }

    private async Task ReloadFinanceAsync()
    {
        var selectedAccountId = SelectedAccount?.Id;
        var selectedParentId = SelectedAccountParent?.Id;
        var selectedPeriodId = SelectedFiscalPeriod?.Id;
        Accounts.Clear();
        foreach (var account in await Api.GetAccountsAsync()) Accounts.Add(account);
        AccountParents.Clear();
        AccountParents.Add(new AccountParentOption(null, Loc.Get("Settings.NoParentAccount")));
        foreach (var account in Accounts)
        {
            AccountParents.Add(new AccountParentOption(account.Id, $"{account.Code} · {account.Name}"));
        }

        FiscalPeriods.Clear();
        foreach (var period in await Api.GetFiscalPeriodsAsync()) FiscalPeriods.Add(period);
        SelectedAccount = Accounts.FirstOrDefault(item => item.Id == selectedAccountId);
        if (SelectedAccount is not null)
        {
            SelectedAccountParent = AccountParents.FirstOrDefault(item => item.Id == SelectedAccount.ParentAccountId)
                ?? AccountParents.FirstOrDefault();
        }
        else if (EditingAccountId is null)
        {
            SelectedAccountParent = AccountParents.FirstOrDefault(item => item.Id == selectedParentId)
                ?? AccountParents.FirstOrDefault();
        }

        SelectedFiscalPeriod = FiscalPeriods.FirstOrDefault(item => item.Id == selectedPeriodId);
        if (EditingAccountId is not null && SelectedAccount is null) ResetAccountEditor();
        if (EditingFiscalPeriodId is not null && SelectedFiscalPeriod is null) NewFiscalPeriod();
    }

    private void ResetAccountEditor()
    {
        SelectedAccount = null;
        EditingAccountId = null;
        SelectedAccountParent = AccountParents.FirstOrDefault();
        AccountCode = string.Empty;
        AccountName = string.Empty;
        AccountType = "Asset";
        AccountNormalBalance = "Debit";
        AccountDescription = string.Empty;
        AccountIsActive = true;
        AccountEditorTitle = Loc.Get("Settings.NewAccount");
    }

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
