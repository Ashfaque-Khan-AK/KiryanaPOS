using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record CashTransactionRow(
    string TimeText,
    string TypeText,
    string DirectionText,
    string AmountText,
    string DescriptionText,
    string SourceDocument);

public sealed record ExpenseRow(
    Guid Id,
    string DateText,
    string DocumentNumber,
    string CategoryName,
    string MethodName,
    string Description,
    string PayeeText,
    string AmountText,
    string StatusText,
    bool CanReverse);

public partial class CashViewModel : PageViewModel
{
    private CashStatusDto? _status;

    public CashViewModel(ApiClient api)
        : base(api)
    {
    }

    public override string PageTitleKey => "Cash.Title";

    public ObservableCollection<CashTransactionRow> Transactions { get; } = [];

    public ObservableCollection<ExpenseRow> RecentExpenses { get; } = [];

    public ObservableCollection<ExpenseCategoryDto> ExpenseCategories { get; } = [];

    public ObservableCollection<PaymentMethodDto> PaymentMethods { get; } = [];

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _isClosed = true;

    [ObservableProperty]
    private string _sessionStateText = string.Empty;

    [ObservableProperty]
    private string _sessionDocument = string.Empty;

    [ObservableProperty]
    private string _registerName = string.Empty;

    [ObservableProperty]
    private string _openedAtText = string.Empty;

    [ObservableProperty]
    private string _openingFloatText = "Rs 0.00";

    [ObservableProperty]
    private string _expectedCashText = "Rs 0.00";

    [ObservableProperty]
    private bool _hasTransactions;

    [ObservableProperty]
    private bool _hasRecentExpenses;

    [ObservableProperty]
    private string _openFloatInput = string.Empty;

    [ObservableProperty]
    private string _openNotes = string.Empty;

    [ObservableProperty]
    private string _closeCountedInput = string.Empty;

    [ObservableProperty]
    private string _closeNotes = string.Empty;

    [ObservableProperty]
    private ExpenseCategoryDto? _selectedExpenseCategory;

    [ObservableProperty]
    private PaymentMethodDto? _selectedExpenseMethod;

    [ObservableProperty]
    private string _expenseAmount = string.Empty;

    [ObservableProperty]
    private string _expenseDescription = string.Empty;

    [ObservableProperty]
    private string _expensePayee = string.Empty;

    [ObservableProperty]
    private string _expenseReference = string.Empty;

    [ObservableProperty]
    private ExpenseRow? _selectedExpense;

    partial void OnSelectedExpenseChanged(ExpenseRow? value) =>
        OnPropertyChanged(nameof(CanReverseSelectedExpense));

    public bool CanReverseSelectedExpense => SelectedExpense?.CanReverse == true;

    [ObservableProperty]
    private string _expenseReversalReason = string.Empty;

    public override Task LoadAsync() => RunAsync(async () =>
    {
        var bootstrap = await Api.GetBootstrapAsync();
        PopulatePaymentMethods(bootstrap.PaymentMethods, SelectedExpenseMethod?.Id);
        ApplyStatus(await Api.GetCashStatusAsync());
    });

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private async Task OpenSessionAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var floatText = string.IsNullOrWhiteSpace(OpenFloatInput) ? "0" : OpenFloatInput;
        if (!Formatters.TryParseMoney(floatText, out var openingFloat))
        {
            ShowErrorKey("Validation.AmountInvalid");
            return;
        }

        await RunAsync(async () =>
        {
            var status = await Api.OpenCashSessionAsync(new OpenCashSessionRequest(
                openingFloat,
                string.IsNullOrWhiteSpace(OpenNotes) ? null : OpenNotes.Trim()));
            ApplyStatus(status);
            OpenFloatInput = string.Empty;
            OpenNotes = string.Empty;
            NotifyDataChanged();
            ShowStatusKey("Cash.OpenedSuccess");
        });
    }

    [RelayCommand]
    private async Task CloseSessionAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (!Formatters.TryParseMoney(CloseCountedInput, out var countedCash))
        {
            ShowErrorKey("Validation.AmountInvalid");
            return;
        }

        await RunAsync(async () =>
        {
            var status = await Api.CloseCashSessionAsync(new CloseCashSessionRequest(
                countedCash,
                string.IsNullOrWhiteSpace(CloseNotes) ? null : CloseNotes.Trim()));
            ApplyStatus(status);
            CloseCountedInput = string.Empty;
            CloseNotes = string.Empty;
            NotifyDataChanged();
            ShowStatusKey("Cash.ClosedSuccess");
        });
    }

    [RelayCommand]
    private async Task CreateExpenseAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (SelectedExpenseCategory is null)
        {
            ShowErrorKey("Validation.CategoryRequired");
            return;
        }

        if (SelectedExpenseMethod is null)
        {
            ShowErrorKey("Validation.PaymentMethodRequired");
            return;
        }

        if (!Formatters.TryParseMoney(ExpenseAmount, out var amount) || amount <= 0)
        {
            ShowErrorKey("Validation.AmountInvalid");
            return;
        }

        if (string.IsNullOrWhiteSpace(ExpenseDescription))
        {
            ShowErrorKey("Validation.DescriptionRequired");
            return;
        }

        var categoryId = SelectedExpenseCategory.Id;
        var methodId = SelectedExpenseMethod.Id;
        await RunAsync(async () =>
        {
            var expense = await Api.CreateExpenseAsync(new CreateExpenseRequest(
                categoryId,
                methodId,
                amount,
                ExpenseDescription.Trim(),
                string.IsNullOrWhiteSpace(ExpensePayee) ? null : ExpensePayee.Trim(),
                string.IsNullOrWhiteSpace(ExpenseReference) ? null : ExpenseReference.Trim()));
            ApplyStatus(await Api.GetCashStatusAsync());
            SelectedExpenseCategory = ExpenseCategories.FirstOrDefault(item => item.Id == categoryId);
            SelectedExpenseMethod = PaymentMethods.FirstOrDefault(item => item.Id == methodId);
            ExpenseAmount = string.Empty;
            ExpenseDescription = string.Empty;
            ExpensePayee = string.Empty;
            ExpenseReference = string.Empty;
            NotifyDataChanged();
            ShowStatusKey("Cash.ExpenseSaved", expense.DocumentNumber);
        });
    }

    [RelayCommand]
    private async Task ReverseExpenseAsync()
    {
        if (IsBusy || SelectedExpense is not { CanReverse: true } expense)
        {
            return;
        }

        await RunAsync(async () =>
        {
            var result = await Api.ReverseExpenseAsync(expense.Id, new ReverseExpenseRequest(
                string.IsNullOrWhiteSpace(ExpenseReversalReason) ? null : ExpenseReversalReason.Trim()));
            ExpenseReversalReason = string.Empty;
            ApplyStatus(await Api.GetCashStatusAsync());
            NotifyDataChanged();
            ShowStatusKey("Cash.ExpenseReversed", result.DocumentNumber);
        });
    }

    protected override void OnLanguageChanged() => ProjectStatus();

    private void PopulatePaymentMethods(IEnumerable<PaymentMethodDto> methods, Guid? preferredId)
    {
        PaymentMethods.Clear();
        foreach (var method in methods)
        {
            PaymentMethods.Add(method);
        }

        SelectedExpenseMethod = PaymentMethods.FirstOrDefault(item => item.Id == preferredId)
            ?? FindDefaultCashPayment(PaymentMethods);
    }

    private void ApplyStatus(CashStatusDto status)
    {
        _status = status;
        var categoryId = SelectedExpenseCategory?.Id;
        if (status.ExpenseCategories.Count > 0)
        {
            ExpenseCategories.Clear();
            foreach (var category in status.ExpenseCategories)
            {
                ExpenseCategories.Add(category);
            }

            SelectedExpenseCategory = ExpenseCategories.FirstOrDefault(item => item.Id == categoryId) ?? ExpenseCategories[0];
        }

        ProjectStatus();
    }

    private void ProjectStatus()
    {
        var status = _status;
        if (status is null)
        {
            return;
        }

        IsOpen = status.IsOpen;
        IsClosed = !status.IsOpen;
        SessionStateText = Loc.Get(status.IsOpen ? "Cash.SessionOpen" : "Cash.SessionClosed");
        SessionDocument = status.DocumentNumber ?? "-";
        RegisterName = status.RegisterName;
        OpenedAtText = status.OpenedAtUtc is { } openedAt ? Formatters.DateTime(openedAt) : "-";
        OpeningFloatText = Formatters.Money(status.OpeningFloatPaisa);
        ExpectedCashText = Formatters.Money(status.ExpectedCashPaisa);

        Transactions.Clear();
        foreach (var item in status.Transactions)
        {
            var typeKey = "CashTx." + item.TransactionType;
            var directionKey = "Direction." + item.Direction;
            Transactions.Add(new CashTransactionRow(
                Formatters.DateTime(item.OccurredAtUtc),
                Loc.GetOrRaw(typeKey, item.TransactionType),
                Loc.GetOrRaw(directionKey, item.Direction),
                Formatters.Money(item.AmountPaisa),
                string.IsNullOrWhiteSpace(item.Description) ? "-" : item.Description,
                string.IsNullOrWhiteSpace(item.SourceDocumentNumber) ? "-" : item.SourceDocumentNumber));
        }

        HasTransactions = Transactions.Count > 0;

        var selectedExpenseId = SelectedExpense?.Id;
        RecentExpenses.Clear();
        foreach (var item in status.RecentExpenses)
        {
            RecentExpenses.Add(new ExpenseRow(
                item.Id,
                Formatters.DateTime(item.ExpenseDateUtc),
                item.DocumentNumber,
                item.CategoryName,
                item.PaymentMethodName,
                item.Description,
                string.IsNullOrWhiteSpace(item.PayeeName) ? "-" : item.PayeeName,
                Formatters.Money(item.AmountPaisa),
                DisplayText.Status(item.Status),
                string.Equals(item.Status, "Posted", StringComparison.OrdinalIgnoreCase) && item.ReversalOfExpenseId is null));
        }

        SelectedExpense = RecentExpenses.FirstOrDefault(item => item.Id == selectedExpenseId);
        HasRecentExpenses = RecentExpenses.Count > 0;
    }
}
