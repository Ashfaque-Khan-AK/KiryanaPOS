using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Desktop.Localization;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record PartyRow(
    Guid Id,
    string Code,
    string Name,
    string Phone,
    string Address,
    string BalanceText,
    string CreditLimitText,
    bool IsActive);

public sealed record PartyPaymentRow(
    Guid Id,
    string DocumentNumber,
    string DateText,
    string PurposeText,
    string DirectionText,
    string AmountText,
    string ReferenceText,
    string StatusText,
    bool CanReverse);

public partial class PartySectionViewModel : OperationViewModel
{
    private readonly bool _isCustomer;
    private IReadOnlyList<CustomerDto> _customers = [];
    private IReadOnlyList<SupplierDto> _suppliers = [];
    private IReadOnlyList<PaymentListItemDto> _payments = [];
    private Guid? _editingId;
    private bool _suppressSelection;

    public PartySectionViewModel(ApiClient api, bool isCustomer)
        : base(api)
    {
        _isCustomer = isCustomer;
        LocalizationManager.Instance.LanguageChanged += OnLanguageChanged;
    }

    public ObservableCollection<PartyRow> Parties { get; } = [];

    public ObservableCollection<PaymentMethodDto> PaymentMethods { get; } = [];

    public ObservableCollection<PartyPaymentRow> Payments { get; } = [];

    public event EventHandler? DataChanged;

    public string SectionTitle => Loc.Get(_isCustomer ? "Parties.Customers" : "Parties.Suppliers");

    public string NewButtonText => Loc.Get(_isCustomer ? "Parties.NewCustomer" : "Parties.NewSupplier");

    public string PaymentTitle => Loc.Get(_isCustomer ? "Parties.ReceivePayment" : "Parties.PaySupplier");

    public string PaymentButtonText => Loc.Get(_isCustomer ? "Parties.ReceivePaymentButton" : "Parties.PaySupplierButton");

    public string BalanceHeader => Loc.Get("Parties.Balance");

    public string EditorTitle => Loc.Get(
        IsNewParty
            ? (_isCustomer ? "Parties.NewCustomerTitle" : "Parties.NewSupplierTitle")
            : "Parties.EditTitle");

    public string PaymentTargetText => SelectedParty is null
        ? Loc.Get("Parties.SelectPrompt")
        : $"{SelectedParty.Name} ({SelectedParty.BalanceText})";

    [ObservableProperty]
    private string _searchText = string.Empty;

    partial void OnSearchTextChanged(string value) => ProjectRows();

    [ObservableProperty]
    private PartyRow? _selectedParty;

    partial void OnSelectedPartyChanged(PartyRow? value)
    {
        OnPropertyChanged(nameof(PaymentTargetText));
        if (_suppressSelection || value is null)
        {
            ProjectPayments();
            return;
        }

        OpenEditorForRow(value);
        ProjectPayments();
    }

    [ObservableProperty]
    private bool _hasNoParties = true;

    [ObservableProperty]
    private bool _isEditorOpen;

    [ObservableProperty]
    private bool _isNewParty = true;

    [ObservableProperty]
    private string _editorCode = string.Empty;

    [ObservableProperty]
    private string _editorName = string.Empty;

    [ObservableProperty]
    private string _editorPhone = string.Empty;

    [ObservableProperty]
    private string _editorAddress = string.Empty;

    [ObservableProperty]
    private string _editorCreditLimit = "0";

    [ObservableProperty]
    private bool _editorIsActive = true;

    [ObservableProperty]
    private PaymentMethodDto? _selectedPaymentMethod;

    [ObservableProperty]
    private string _paymentAmount = string.Empty;

    [ObservableProperty]
    private string _paymentReference = string.Empty;

    [ObservableProperty]
    private string _paymentNotes = string.Empty;

    [ObservableProperty]
    private bool _hasPayments;

    [ObservableProperty]
    private PartyPaymentRow? _selectedPayment;

    partial void OnSelectedPaymentChanged(PartyPaymentRow? value) =>
        OnPropertyChanged(nameof(CanReverseSelectedPayment));

    public bool CanReverseSelectedPayment => SelectedPayment?.CanReverse == true;

    [ObservableProperty]
    private string _paymentReversalReason = string.Empty;

    public Task LoadAsync() => RunAsync(async () =>
    {
        var bootstrap = await Api.GetBootstrapAsync();
        var methodId = SelectedPaymentMethod?.Id;
        PaymentMethods.Clear();
        foreach (var method in bootstrap.PaymentMethods)
        {
            PaymentMethods.Add(method);
        }

        SelectedPaymentMethod = PaymentMethods.FirstOrDefault(item => item.Id == methodId)
            ?? FindDefaultCashPayment(PaymentMethods);
        _payments = await Api.GetPaymentsAsync();
        await ReloadPartiesAsync();
        CloseEditor();
        ClearPaymentForm();
        ProjectPayments();
    });

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private void NewParty()
    {
        ClearMessages();
        _editingId = null;
        IsNewParty = true;
        _suppressSelection = true;
        SelectedParty = null;
        _suppressSelection = false;
        EditorCode = string.Empty;
        EditorName = string.Empty;
        EditorPhone = string.Empty;
        EditorAddress = string.Empty;
        EditorCreditLimit = "0";
        EditorIsActive = true;
        IsEditorOpen = true;
        OnPropertyChanged(nameof(EditorTitle));
        OnPropertyChanged(nameof(PaymentTargetText));
    }

    [RelayCommand]
    private void CancelEdit()
    {
        CloseEditor();
        ClearMessages();
    }

    [RelayCommand]
    private async Task SavePartyAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(EditorName))
        {
            ShowErrorKey("Validation.NameRequired");
            return;
        }

        if (!Formatters.TryParseMoney(EditorCreditLimit, out var creditLimit))
        {
            ShowErrorKey("Validation.AmountInvalid");
            return;
        }

        var request = new SavePartyRequest(
            IsNewParty ? null : _editingId,
            string.IsNullOrWhiteSpace(EditorCode) ? null : EditorCode.Trim(),
            EditorName.Trim(),
            string.IsNullOrWhiteSpace(EditorPhone) ? null : EditorPhone.Trim(),
            string.IsNullOrWhiteSpace(EditorAddress) ? null : EditorAddress.Trim(),
            creditLimit,
            EditorIsActive);
        await RunAsync(async () =>
        {
            Guid savedId;
            string savedCode;
            string savedName;
            if (_isCustomer)
            {
                var saved = await Api.SaveCustomerAsync(request);
                savedId = saved.Id;
                savedCode = saved.Code;
                savedName = saved.Name;
            }
            else
            {
                var saved = await Api.SaveSupplierAsync(request);
                savedId = saved.Id;
                savedCode = saved.Code;
                savedName = saved.Name;
            }

            await ReloadPartiesAsync();
            CloseEditor();
            SelectById(savedId);
            DataChanged?.Invoke(this, EventArgs.Empty);
            ShowStatusKey("Parties.Saved", savedCode, savedName);
        });
    }

    [RelayCommand]
    private async Task SubmitPaymentAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (SelectedParty is null)
        {
            ShowErrorKey("Validation.PartyRequired");
            return;
        }

        if (SelectedPaymentMethod is null)
        {
            ShowErrorKey("Validation.PaymentMethodRequired");
            return;
        }

        if (!Formatters.TryParseMoney(PaymentAmount, out var amount) || amount <= 0)
        {
            ShowErrorKey("Validation.AmountInvalid");
            return;
        }

        var request = new PartyPaymentRequest(
            SelectedParty.Id,
            SelectedPaymentMethod.Id,
            amount,
            string.IsNullOrWhiteSpace(PaymentReference) ? null : PaymentReference.Trim(),
            string.IsNullOrWhiteSpace(PaymentNotes) ? null : PaymentNotes.Trim());
        await RunAsync(async () =>
        {
            PartyPaymentResultDto result;
            if (_isCustomer)
            {
                result = await Api.ReceiveCustomerPaymentAsync(SelectedParty.Id, request);
            }
            else
            {
                result = await Api.PaySupplierAsync(SelectedParty.Id, request);
            }

            var partyId = SelectedParty.Id;
            await ReloadPartiesAsync();
            SelectById(partyId);
            _payments = await Api.GetPaymentsAsync();
            ProjectPayments();
            ClearPaymentForm();
            DataChanged?.Invoke(this, EventArgs.Empty);
            ShowStatusKey(
                _isCustomer ? "Parties.PaymentReceived" : "Parties.PaymentPaid",
                result.DocumentNumber,
                Formatters.Money(result.AmountPaisa),
                Formatters.Money(result.NewPartyBalancePaisa));
        });
    }

    [RelayCommand]
    private async Task ReverseSelectedPaymentAsync()
    {
        if (IsBusy || SelectedParty is null || SelectedPayment is not { CanReverse: true } payment)
        {
            return;
        }

        var partyId = SelectedParty.Id;
        await RunAsync(async () =>
        {
            var result = await Api.ReversePaymentAsync(payment.Id, new ReversePaymentRequest(
                null,
                string.IsNullOrWhiteSpace(PaymentReversalReason) ? null : PaymentReversalReason.Trim()));
            PaymentReversalReason = string.Empty;
            await ReloadPartiesAsync();
            SelectById(partyId);
            _payments = await Api.GetPaymentsAsync();
            ProjectPayments();
            DataChanged?.Invoke(this, EventArgs.Empty);
            ShowStatusKey(
                "Parties.PaymentReversed",
                result.DocumentNumber,
                Formatters.Money(result.AmountPaisa),
                Formatters.Money(result.NewPartyBalancePaisa));
        });
    }

    private async Task ReloadPartiesAsync()
    {
        if (_isCustomer)
        {
            _customers = await Api.GetCustomersAsync();
        }
        else
        {
            _suppliers = await Api.GetSuppliersAsync();
        }

        ProjectRows();
    }

    private void ProjectPayments()
    {
        var partyId = SelectedParty?.Id;
        var selectedPaymentId = SelectedPayment?.Id;
        Payments.Clear();
        if (partyId is not null)
        {
            foreach (var item in _payments.Where(item => item.PartyId == partyId))
            {
                Payments.Add(new PartyPaymentRow(
                    item.Id,
                    item.DocumentNumber,
                    Formatters.DateTime(item.PaidAtUtc),
                    Loc.GetOrRaw("PaymentPurpose." + item.Purpose, item.Purpose),
                    Loc.GetOrRaw("Direction." + item.Direction, item.Direction),
                    Formatters.Money(item.AmountPaisa),
                    string.IsNullOrWhiteSpace(item.ReferenceNumber) ? "-" : item.ReferenceNumber,
                    DisplayText.Status(item.Status),
                    string.Equals(item.Status, "Posted", StringComparison.OrdinalIgnoreCase)
                        && item.Purpose is "CustomerReceipt" or "SupplierPayment"));
            }
        }

        SelectedPayment = Payments.FirstOrDefault(item => item.Id == selectedPaymentId);
        HasPayments = Payments.Count > 0;
    }

    private void ProjectRows()
    {
        var search = SearchText.Trim();
        _suppressSelection = true;
        SelectedParty = null;
        Parties.Clear();
        if (_isCustomer)
        {
            foreach (var item in _customers.Where(item => Matches(item.Code, item.Name, item.Phone, search)))
            {
                Parties.Add(new PartyRow(
                    item.Id,
                    item.Code,
                    item.Name,
                    item.Phone ?? string.Empty,
                    item.Address ?? string.Empty,
                    Formatters.Money(item.BalancePaisa),
                    Formatters.Money(item.CreditLimitPaisa),
                    item.IsActive));
            }
        }
        else
        {
            foreach (var item in _suppliers.Where(item => Matches(item.Code, item.Name, item.Phone, search)))
            {
                Parties.Add(new PartyRow(
                    item.Id,
                    item.Code,
                    item.Name,
                    item.Phone ?? string.Empty,
                    item.Address ?? string.Empty,
                    Formatters.Money(item.BalancePaisa),
                    Formatters.Money(item.CreditLimitPaisa),
                    item.IsActive));
            }
        }

        _suppressSelection = false;
        HasNoParties = Parties.Count == 0;
        OnPropertyChanged(nameof(PaymentTargetText));
    }

    private static bool Matches(string code, string name, string? phone, string search)
    {
        if (search.Length == 0)
        {
            return true;
        }

        return code.Contains(search, StringComparison.OrdinalIgnoreCase)
               || name.Contains(search, StringComparison.OrdinalIgnoreCase)
               || (phone?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private void RebuildRowsKeepingSelection(Guid? selectedId, bool selectRow)
    {
        ProjectRows();
        if (selectRow && selectedId is not null)
        {
            SelectById(selectedId.Value);
        }
    }

    private void SelectById(Guid id)
    {
        var row = Parties.FirstOrDefault(item => item.Id == id);
        _suppressSelection = true;
        SelectedParty = row;
        _suppressSelection = false;
        OnPropertyChanged(nameof(PaymentTargetText));
    }

    private void OpenEditorForRow(PartyRow row)
    {
        _editingId = row.Id;
        IsNewParty = false;
        EditorCode = row.Code;
        EditorName = row.Name;
        EditorPhone = row.Phone;
        EditorAddress = row.Address;
        if (_isCustomer)
        {
            var dto = _customers.First(item => item.Id == row.Id);
            EditorCreditLimit = Formatters.InputMoney(dto.CreditLimitPaisa);
            EditorIsActive = dto.IsActive;
        }
        else
        {
            var dto = _suppliers.First(item => item.Id == row.Id);
            EditorCreditLimit = Formatters.InputMoney(dto.CreditLimitPaisa);
            EditorIsActive = dto.IsActive;
        }

        IsEditorOpen = true;
        OnPropertyChanged(nameof(EditorTitle));
    }

    private void CloseEditor()
    {
        IsEditorOpen = false;
        _editingId = null;
        _suppressSelection = true;
        SelectedParty = null;
        _suppressSelection = false;
        OnPropertyChanged(nameof(PaymentTargetText));
        ProjectPayments();
    }

    private void ClearPaymentForm()
    {
        PaymentAmount = string.Empty;
        PaymentReference = string.Empty;
        PaymentNotes = string.Empty;
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RefreshTransientMessages();
        RebuildRowsKeepingSelection(SelectedParty?.Id, selectRow: true);
        OnPropertyChanged(nameof(SectionTitle));
        OnPropertyChanged(nameof(NewButtonText));
        OnPropertyChanged(nameof(PaymentTitle));
        OnPropertyChanged(nameof(PaymentButtonText));
        OnPropertyChanged(nameof(BalanceHeader));
        OnPropertyChanged(nameof(EditorTitle));
        OnPropertyChanged(nameof(PaymentTargetText));
    }
}

public partial class PartiesViewModel : PageViewModel
{
    public PartiesViewModel(ApiClient api)
        : base(api)
    {
        Customers = new PartySectionViewModel(api, isCustomer: true);
        Suppliers = new PartySectionViewModel(api, isCustomer: false);
        Customers.DataChanged += OnSectionDataChanged;
        Suppliers.DataChanged += OnSectionDataChanged;
    }

    private void OnSectionDataChanged(object? sender, EventArgs e) => NotifyDataChanged();

    public override string PageTitleKey => "Parties.Title";

    public PartySectionViewModel Customers { get; }

    public PartySectionViewModel Suppliers { get; }

    public override async Task LoadAsync()
    {
        await Task.WhenAll(Customers.LoadAsync(), Suppliers.LoadAsync());
    }
}
