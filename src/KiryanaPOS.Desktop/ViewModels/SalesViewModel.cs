using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Printing;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record SaleRow(
    Guid Id,
    string DocumentNumber,
    string DateText,
    string CustomerText,
    string TotalText,
    string CreditText,
    string StatusText,
    string ItemCountText);

public sealed record SaleDetailItemRow(
    string ProductName,
    string QuantityText,
    string UnitPriceText,
    string DetailsText,
    string TotalText,
    string ReturnedText,
    string ReturnableText);

public sealed record SalePaymentRow(
    string DocumentNumber,
    string MethodName,
    string AmountText,
    string TenderedText,
    string ReferenceText,
    string TimeText);

public sealed record RefundOption(Guid? MethodId, string Name, bool IsCredit, bool RequiresReference, bool IsCashDrawer = false);

public partial class ReturnLineDraft : ObservableObject
{
    public ReturnLineDraft(SaleDetailItemDto item)
    {
        SaleItemId = item.Id;
        ProductName = item.ProductName;
        SoldText = Formatters.QuantityWithUnit(item.QuantityMilli, item.UnitName);
        ReturnedText = Formatters.QuantityWithUnit(item.ReturnedQuantityMilli, item.UnitName);
        ReturnableText = Formatters.QuantityWithUnit(item.ReturnableQuantityMilli, item.UnitName);
        ReturnableQuantityMilli = item.ReturnableQuantityMilli;
        UnitName = item.UnitName;
    }

    public Guid SaleItemId { get; }

    public string ProductName { get; }

    public string SoldText { get; }

    public string ReturnedText { get; }

    public string ReturnableText { get; }

    public long ReturnableQuantityMilli { get; }

    public string UnitName { get; }

    [ObservableProperty]
    private string _quantityText = "0";

    [ObservableProperty]
    private bool _restock = true;
}

public partial class SalesViewModel : PageViewModel
{
    private readonly ObservableCollection<PaymentMethodDto> _paymentMethods = [];
    private IReadOnlyList<SaleListItemDto> _sales = [];
    private SaleDetailDto? _detail;
    private bool _suppressSelection;

    public SalesViewModel(ApiClient api)
        : base(api)
    {
    }

    public override string PageTitleKey => "Sales.Title";

    public ObservableCollection<SaleRow> Sales { get; } = [];

    public ObservableCollection<SaleDetailItemRow> DetailItems { get; } = [];

    public ObservableCollection<SalePaymentRow> DetailPayments { get; } = [];

    public ObservableCollection<ReturnLineDraft> ReturnLines { get; } = [];

    public ObservableCollection<RefundOption> RefundOptions { get; } = [];

    [ObservableProperty]
    private string _searchText = string.Empty;

    partial void OnSearchTextChanged(string value) => ProjectSales();

    [ObservableProperty]
    private bool _hasNoSales = true;

    [ObservableProperty]
    private SaleRow? _selectedSaleRow;

    partial void OnSelectedSaleRowChanged(SaleRow? value)
    {
        if (_suppressSelection || value is null)
        {
            return;
        }

        var saleId = value.Id;
        _ = RunAsync(() => LoadSaleDetailCoreAsync(saleId));
    }

    [ObservableProperty]
    private bool _hasSaleDetail;

    [ObservableProperty]
    private string _detailDocument = string.Empty;

    [ObservableProperty]
    private string _detailDate = string.Empty;

    [ObservableProperty]
    private string _detailCustomer = string.Empty;

    [ObservableProperty]
    private string _detailStatus = string.Empty;

    [ObservableProperty]
    private string _detailSubtotal = string.Empty;

    [ObservableProperty]
    private string _detailLineDiscount = string.Empty;

    [ObservableProperty]
    private string _detailInvoiceDiscount = string.Empty;

    [ObservableProperty]
    private string _detailTax = string.Empty;

    [ObservableProperty]
    private string _detailGrandTotal = string.Empty;

    [ObservableProperty]
    private string _detailPaid = string.Empty;

    [ObservableProperty]
    private string _detailAdvanceApplied = string.Empty;

    [ObservableProperty]
    private string _detailCredit = string.Empty;

    [ObservableProperty]
    private string _detailChange = string.Empty;

    [ObservableProperty]
    private string _detailNotes = string.Empty;

    [ObservableProperty]
    private string _detailSoldBy = string.Empty;

    [ObservableProperty]
    private bool _canReturn;

    [ObservableProperty]
    private bool _canReverse;

    [ObservableProperty]
    private bool _hasReturnLines;

    [ObservableProperty]
    private bool _isCustomerSale;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoPayments))]
    private bool _hasPayments;

    public bool HasNoPayments => !HasPayments;

    [ObservableProperty]
    private string _returnReason = string.Empty;

    [ObservableProperty]
    private string _returnNotes = string.Empty;

    [ObservableProperty]
    private string _refundReference = string.Empty;

    [ObservableProperty]
    private RefundOption? _selectedRefundOption;

    [ObservableProperty]
    private bool _hasLastReturn;

    [ObservableProperty]
    private string _lastReturnDocument = string.Empty;

    [ObservableProperty]
    private string _lastReturnOriginal = string.Empty;

    [ObservableProperty]
    private string _lastReturnTotal = string.Empty;

    [ObservableProperty]
    private string _lastReturnRefunded = string.Empty;

    [ObservableProperty]
    private string _lastReturnCredit = string.Empty;

    [ObservableProperty]
    private string _lastReturnRestored = string.Empty;

    [ObservableProperty]
    private string _lastReturnCustomer = string.Empty;

    public override Task LoadAsync() => RunAsync(async () =>
    {
        var bootstrap = await Api.GetBootstrapAsync();
        _paymentMethods.Clear();
        foreach (var method in bootstrap.PaymentMethods)
        {
            _paymentMethods.Add(method);
        }

        _sales = await Api.GetSalesAsync();
        ProjectSales();
        if (_detail is not null)
        {
            SelectSaleRow(_detail.Id);
            await LoadSaleDetailCoreAsync(_detail.Id);
        }
        else
        {
            ClearDetail();
        }
    });

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private Task PrintReceiptAsync() => RunAsync(async () =>
    {
        if (_detail is null) return;
        var job = await Api.CreatePrintJobAsync(new CreatePrintJobRequest("SaleReceipt", _detail.Id));
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KiryanaPOS", "Receipts");
        Directory.CreateDirectory(directory);
        var safeName = string.Concat(_detail.DocumentNumber.Select(character => char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '_'));
        var path = Path.Combine(directory, $"{safeName}-{job.Id:N}.html");
        await File.WriteAllTextAsync(path, AddAutoPrintScript(job.Payload));
        await Api.UpdatePrintJobStatusAsync(job.Id, new UpdatePrintJobStatusRequest("Printing"));
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        ShowStatusKey("Sales.ReceiptOpened", path);
    });

    private static string AddAutoPrintScript(string html) =>
        html.Contains("window.print", StringComparison.OrdinalIgnoreCase)
            ? html
            : html.Replace("</body>", "<script>window.addEventListener('load',()=>window.print());</script></body>", StringComparison.OrdinalIgnoreCase);

    private static string BuildReceiptHtml(SaleDetailDto sale)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
        var rows = string.Join(Environment.NewLine, sale.Items.Select(item =>
            $"<tr><td>{E(item.ProductName)}</td><td>{E(Formatters.QuantityWithUnit(item.QuantityMilli, item.UnitName))}</td><td>{E(Formatters.Money(item.UnitPricePaisa))}</td><td>{E(Formatters.Money(item.LineTotalPaisa))}</td></tr>"));
        var payments = string.Join(Environment.NewLine, sale.Payments.Select(payment =>
            $"<tr><td>{E(payment.MethodName)}</td><td>{E(Formatters.Money(payment.AmountPaisa))}</td><td>{E(payment.ReferenceNumber)}</td></tr>"));
        return "<!doctype html><html><head><meta charset=\"utf-8\"><title>" + E(sale.DocumentNumber)
            + "</title><style>@page { size: 80mm auto; margin: 4mm } body { width: 72mm; margin: auto; font: 12px Arial,sans-serif; color: #111 } h1 { text-align: center; font-size: 18px; margin: 4px } p { margin: 4px 0 } table { width: 100%; border-collapse: collapse; margin: 8px 0 } th,td { padding: 4px 2px; border-bottom: 1px dashed #aaa; text-align: left; vertical-align: top } th { font-size: 10px } .total { font-weight: bold; font-size: 15px } .center { text-align: center }</style></head><body>"
            + "<h1>KiryanaPOS</h1><p class=\"center\">Sales receipt</p><p><b>Invoice:</b> " + E(sale.DocumentNumber)
            + "<br><b>Date:</b> " + E(Formatters.DateTime(sale.SaleDateUtc)) + "<br><b>Customer:</b> " + E(DisplayText.Customer(sale.CustomerName))
            + "<br><b>Cashier:</b> " + E(sale.SoldByName) + "</p><table><thead><tr><th>Item</th><th>Qty</th><th>Price</th><th>Total</th></tr></thead><tbody>"
            + rows + "</tbody></table><p>Subtotal: " + E(Formatters.Money(sale.SubtotalPaisa)) + "<br>Line discount: "
            + E(Formatters.Money(sale.LineDiscountTotalPaisa)) + "<br>Invoice discount: " + E(Formatters.Money(sale.InvoiceDiscountPaisa))
            + "<br>Tax: " + E(Formatters.Money(sale.TaxTotalPaisa)) + "</p><p class=\"total\">TOTAL: " + E(Formatters.Money(sale.GrandTotalPaisa))
            + "</p><p>Paid: " + E(Formatters.Money(sale.PaidTotalPaisa)) + "<br>Credit: " + E(Formatters.Money(sale.CreditPaisa))
            + "<br>Change: " + E(Formatters.Money(sale.ChangePaisa)) + "</p><table><thead><tr><th>Payment</th><th>Amount</th><th>Reference</th></tr></thead><tbody>"
            + payments + "</tbody></table><p class=\"center\">Thank you</p><script>window.addEventListener('load',()=>window.print());</script></body></html>";
    }

    [RelayCommand]
    private Task ReverseSaleAsync() => RunAsync(async () =>
    {
        if (_detail is null || !CanReverse) return;
        if (SelectedRefundOption is null)
        {
            ShowErrorKey("Validation.RefundMethodRequired");
            return;
        }
        var saleId = _detail.Id;
        var result = await Api.ReverseSaleAsync(saleId, new ReverseSaleRequest(
            string.IsNullOrWhiteSpace(ReturnReason) ? "Full sale reversal" : ReturnReason.Trim(),
            SelectedRefundOption.MethodId,
            string.IsNullOrWhiteSpace(RefundReference) ? null : RefundReference.Trim(),
            string.IsNullOrWhiteSpace(ReturnNotes) ? null : ReturnNotes.Trim()));
        LastReturnDocument = result.DocumentNumber;
        LastReturnOriginal = result.OriginalSaleNumber;
        LastReturnTotal = Formatters.Money(result.GrandTotalPaisa);
        LastReturnRefunded = Formatters.Money(result.RefundedPaisa);
        LastReturnCredit = Formatters.Money(result.CreditPaisa);
        LastReturnRestored = Formatters.Money(result.InventoryCostRestoredPaisa);
        LastReturnCustomer = DisplayText.Customer(result.CustomerName);
        HasLastReturn = true;
        ReturnReason = string.Empty;
        ReturnNotes = string.Empty;
        RefundReference = string.Empty;
        _sales = await Api.GetSalesAsync();
        ProjectSales();
        SelectSaleRow(saleId);
        await LoadSaleDetailCoreAsync(saleId);
        NotifyDataChanged();
        ShowStatusKey("Sales.Reversed", result.OriginalSaleNumber, result.DocumentNumber);
    });

    [RelayCommand]
    private async Task SubmitReturnAsync()
    {
        if (IsBusy || _detail is null)
        {
            return;
        }

        var returnLines = new List<SaleReturnLineRequest>();
        foreach (var draft in ReturnLines)
        {
            if (!Formatters.TryParseQuantity(draft.QuantityText, out var quantity) || quantity < 0)
            {
                ShowErrorKey("Validation.QuantityInvalid");
                return;
            }

            if (quantity == 0)
            {
                continue;
            }

            if (quantity > draft.ReturnableQuantityMilli)
            {
                ShowErrorKey("Validation.ReturnQuantityExceeds", draft.ProductName, draft.ReturnableText);
                return;
            }

            returnLines.Add(new SaleReturnLineRequest(draft.SaleItemId, quantity, draft.Restock));
        }

        if (returnLines.Count == 0)
        {
            ShowErrorKey("Sales.NothingToReturn");
            return;
        }

        if (SelectedRefundOption is null)
        {
            ShowErrorKey("Validation.RefundMethodRequired");
            return;
        }

        var saleId = _detail.Id;
        var request = new CreateSaleReturnRequest(
            saleId,
            returnLines,
            string.IsNullOrWhiteSpace(ReturnReason) ? null : ReturnReason.Trim(),
            SelectedRefundOption.MethodId,
            string.IsNullOrWhiteSpace(RefundReference) ? null : RefundReference.Trim(),
            string.IsNullOrWhiteSpace(ReturnNotes) ? null : ReturnNotes.Trim());

        await RunAsync(async () =>
        {
            var result = await Api.CreateSaleReturnAsync(saleId, request);
            LastReturnDocument = result.DocumentNumber;
            LastReturnOriginal = result.OriginalSaleNumber;
            LastReturnTotal = Formatters.Money(result.GrandTotalPaisa);
            LastReturnRefunded = Formatters.Money(result.RefundedPaisa);
            LastReturnCredit = Formatters.Money(result.CreditPaisa);
            LastReturnRestored = Formatters.Money(result.InventoryCostRestoredPaisa);
            LastReturnCustomer = DisplayText.Customer(result.CustomerName);
            HasLastReturn = true;
            ReturnReason = string.Empty;
            ReturnNotes = string.Empty;
            RefundReference = string.Empty;

            _sales = await Api.GetSalesAsync();
            ProjectSales();
            SelectSaleRow(saleId);
            await LoadSaleDetailCoreAsync(saleId);
            NotifyDataChanged();
            ShowStatusKey("Returns.Posted", result.DocumentNumber, result.OriginalSaleNumber, Formatters.Money(result.GrandTotalPaisa));
        });
    }

    protected override void OnLanguageChanged()
    {
        ProjectSales();
        if (_detail is not null)
        {
            ProjectDetail(preserveReturnDrafts: true);
        }
    }

    private async Task LoadSaleDetailCoreAsync(Guid saleId)
    {
        _detail = await Api.GetSaleAsync(saleId);
        ProjectDetail(preserveReturnDrafts: false);
    }

    private void ProjectSales()
    {
        var search = SearchText.Trim();
        _suppressSelection = true;
        SelectedSaleRow = null;
        Sales.Clear();
        foreach (var item in _sales)
        {
            var customer = DisplayText.Customer(item.CustomerName);
            if (search.Length > 0
                && !item.DocumentNumber.Contains(search, StringComparison.OrdinalIgnoreCase)
                && !customer.Contains(search, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Sales.Add(new SaleRow(
                item.Id,
                item.DocumentNumber,
                Formatters.DateTime(item.SaleDateUtc),
                customer,
                Formatters.Money(item.GrandTotalPaisa),
                Formatters.Money(item.CreditPaisa),
                DisplayText.Status(item.Status),
                item.ItemCount.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        _suppressSelection = false;
        HasNoSales = Sales.Count == 0;
        if (_detail is not null)
        {
            SelectSaleRow(_detail.Id);
        }
    }

    private void SelectSaleRow(Guid saleId)
    {
        var row = Sales.FirstOrDefault(item => item.Id == saleId);
        _suppressSelection = true;
        SelectedSaleRow = row;
        _suppressSelection = false;
    }

    private void ClearDetail()
    {
        _detail = null;
        HasSaleDetail = false;
        CanReturn = false;
        CanReverse = false;
        HasReturnLines = false;
        IsCustomerSale = false;
        DetailItems.Clear();
        DetailPayments.Clear();
        ReturnLines.Clear();
        RefundOptions.Clear();
    }

    private void ProjectDetail(bool preserveReturnDrafts)
    {
        var detail = _detail;
        if (detail is null)
        {
            return;
        }

        var previousDrafts = preserveReturnDrafts
            ? ReturnLines.ToDictionary(item => item.SaleItemId)
            : new Dictionary<Guid, ReturnLineDraft>();
        var previousRefundMethodId = SelectedRefundOption?.MethodId;
        var previousWasCredit = SelectedRefundOption?.IsCredit ?? true;

        HasSaleDetail = true;
        IsCustomerSale = detail.CustomerId is not null;
        DetailDocument = detail.DocumentNumber;
        DetailDate = Formatters.DateTime(detail.SaleDateUtc);
        DetailCustomer = DisplayText.Customer(detail.CustomerName);
        DetailStatus = DisplayText.Status(detail.Status);
        DetailSubtotal = Formatters.Money(detail.SubtotalPaisa);
        DetailLineDiscount = Formatters.Money(detail.LineDiscountTotalPaisa);
        DetailInvoiceDiscount = Formatters.Money(detail.InvoiceDiscountPaisa);
        DetailTax = Formatters.Money(detail.TaxTotalPaisa);
        DetailGrandTotal = Formatters.Money(detail.GrandTotalPaisa);
        DetailPaid = Formatters.Money(detail.PaidTotalPaisa);
        DetailAdvanceApplied = Formatters.Money(detail.AdvanceAppliedPaisa);
        DetailCredit = Formatters.Money(detail.CreditPaisa);
        DetailChange = Formatters.Money(detail.ChangePaisa);
        DetailNotes = string.IsNullOrWhiteSpace(detail.Notes) ? "-" : detail.Notes;
        DetailSoldBy = detail.SoldByName;

        DetailItems.Clear();
        foreach (var item in detail.Items)
        {
            DetailItems.Add(new SaleDetailItemRow(
                item.ProductName,
                Formatters.QuantityWithUnit(item.QuantityMilli, item.UnitName),
                Formatters.Money(item.UnitPricePaisa),
                $"{Loc.Get("Sales.LineDiscount")}: {Formatters.Money(item.LineDiscountPaisa)} · {Loc.Get("Sales.Tax")}: {Formatters.Money(item.TaxPaisa)}",
                Formatters.Money(item.LineTotalPaisa),
                Formatters.QuantityWithUnit(item.ReturnedQuantityMilli, item.UnitName),
                Formatters.QuantityWithUnit(item.ReturnableQuantityMilli, item.UnitName)));
        }

        DetailPayments.Clear();
        foreach (var payment in detail.Payments)
        {
            DetailPayments.Add(new SalePaymentRow(
                payment.DocumentNumber,
                payment.MethodName,
                Formatters.Money(payment.AmountPaisa),
                payment.TenderedAmountPaisa is { } tendered ? Formatters.Money(tendered) : "-",
                string.IsNullOrWhiteSpace(payment.ReferenceNumber) ? "-" : payment.ReferenceNumber,
                Formatters.DateTime(payment.PaidAtUtc)));
        }

        RefundOptions.Clear();
        if (detail.CustomerId is not null)
        {
            RefundOptions.Add(new RefundOption(null, Loc.Get("Returns.RefundToCredit"), true, false));
        }

        foreach (var method in _paymentMethods)
        {
            RefundOptions.Add(new RefundOption(method.Id, method.Name, false, method.RequiresReference, method.IsCashDrawer));
        }

        SelectedRefundOption = RefundOptions.FirstOrDefault(item =>
                (previousWasCredit && item.IsCredit)
                || (!previousWasCredit && !item.IsCredit && item.MethodId == previousRefundMethodId))
            ?? RefundOptions.FirstOrDefault(item => !item.IsCredit && item.IsCashDrawer)
            ?? RefundOptions.FirstOrDefault();

        ReturnLines.Clear();
        foreach (var item in detail.Items.Where(item => item.ReturnableQuantityMilli > 0))
        {
            var draft = new ReturnLineDraft(item);
            if (previousDrafts.TryGetValue(item.Id, out var previous))
            {
                draft.QuantityText = previous.QuantityText;
                draft.Restock = previous.Restock;
            }

            ReturnLines.Add(draft);
        }

        HasPayments = DetailPayments.Count > 0;
        HasReturnLines = ReturnLines.Count > 0;
        CanReturn = string.Equals(detail.Status, "Posted", StringComparison.OrdinalIgnoreCase) && HasReturnLines;
        CanReverse = CanReturn;
    }
}
