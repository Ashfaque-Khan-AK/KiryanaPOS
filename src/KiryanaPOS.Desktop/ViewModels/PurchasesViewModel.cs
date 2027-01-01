using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Desktop.Localization;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record PurchaseRow(
    Guid Id,
    string DocumentNumber,
    string DateText,
    string SupplierName,
    string InvoiceNumber,
    string TotalText,
    string PaidText,
    string CreditText,
    string StatusText,
    string ItemCountText);

public sealed record PurchaseDetailItemRow(
    string ProductName,
    string QuantityText,
    string UnitCostText,
    string DiscountText,
    string TaxText,
    string TotalText);

public sealed record PurchasePaymentRow(
    string DocumentNumber,
    string MethodName,
    string AmountText,
    string ReferenceText,
    string TimeText);

public sealed record PurchaseRefundOption(Guid? MethodId, string Name);

public sealed record PurchaseReturnRow(
    Guid Id,
    string DocumentNumber,
    string DateText,
    string TotalText,
    string RefundText,
    string CreditText,
    string StatusText,
    bool CanReverse);

public sealed partial class PurchaseReturnLineDraft : ObservableObject
{
    public PurchaseReturnLineDraft(PurchaseDetailItemDto item)
    {
        PurchaseItemId = item.Id;
        ProductName = item.ProductName;
        UnitName = item.UnitName;
        ReturnableQuantityMilli = item.ReturnableQuantityMilli;
        ReturnableText = Formatters.QuantityWithUnit(item.ReturnableQuantityMilli, item.UnitName);
    }
    public Guid PurchaseItemId { get; }
    public string ProductName { get; }
    public string UnitName { get; }
    public long ReturnableQuantityMilli { get; }
    public string ReturnableText { get; }
    [ObservableProperty] private string _quantityText = "0";
}

public sealed partial class PurchaseLineDraft : ObservableObject
{
    private readonly Action<PurchaseLineDraft> _remove;

    public PurchaseLineDraft(
        Guid productId,
        Guid productUnitId,
        string productName,
        string unitName,
        long quantityMilli,
        long unitCostPaisa,
        long lineDiscountPaisa,
        int taxRateBasisPoints,
        string? batchNumber,
        DateOnly? manufacturingDate,
        DateOnly? expiryDate,
        Action<PurchaseLineDraft> remove)
    {
        ProductId = productId;
        ProductUnitId = productUnitId;
        ProductName = productName;
        UnitName = unitName;
        QuantityMilli = quantityMilli;
        UnitCostPaisa = unitCostPaisa;
        LineDiscountPaisa = lineDiscountPaisa;
        BatchNumber = batchNumber;
        ManufacturingDate = manufacturingDate;
        ExpiryDate = expiryDate;
        _remove = remove;
        GrossPaisa = Formatters.QuantityTimesPrice(quantityMilli, unitCostPaisa);
        var net = GrossPaisa - lineDiscountPaisa;
        TaxRateBasisPoints = taxRateBasisPoints;
        TaxPaisa = (long)(((Int128)net * taxRateBasisPoints + 5000) / 10000);
        DetailsText = $"{Formatters.QuantityWithUnit(quantityMilli, unitName)} x {Formatters.Money(unitCostPaisa)} - {Formatters.Money(lineDiscountPaisa)}"
            + (batchNumber is null ? string.Empty : $" · {LocalizationManager.Instance.Get("Purchases.Batch")}: {batchNumber}")
            + (expiryDate is null ? string.Empty : $" · {LocalizationManager.Instance.Get("Purchases.Expiry")}: {expiryDate:yyyy-MM-dd}");
        LineTotalText = Formatters.Money(net + TaxPaisa);
    }

    public Guid ProductId { get; }

    public Guid ProductUnitId { get; }

    public string ProductName { get; }

    public string UnitName { get; }

    public long QuantityMilli { get; }

    public long UnitCostPaisa { get; }

    public long LineDiscountPaisa { get; }

    public string? BatchNumber { get; }

    public DateOnly? ManufacturingDate { get; }

    public DateOnly? ExpiryDate { get; }

    public int TaxRateBasisPoints { get; }

    public long TaxPaisa { get; }

    public long GrossPaisa { get; }

    public string DetailsText { get; }

    public string LineTotalText { get; }

    [RelayCommand]
    private void Remove() => _remove(this);
}

public partial class PurchasesViewModel : PageViewModel
{
    private IReadOnlyList<PurchaseListItemDto> _purchases = [];
    private IReadOnlyList<PurchaseReturnListItemDto> _purchaseReturns = [];
    private PurchaseDetailDto? _detail;
    private readonly Dictionary<Guid, IReadOnlyList<ProductUnitAdminDto>> _productUnits = [];
    private bool _suppressSelection;

    public PurchasesViewModel(ApiClient api)
        : base(api)
    {
    }

    public override string PageTitleKey => "Purchases.Title";

    public ObservableCollection<PurchaseRow> Purchases { get; } = [];

    public ObservableCollection<SupplierDto> Suppliers { get; } = [];

    public ObservableCollection<ProductDto> Products { get; } = [];

    public ObservableCollection<ProductUnitAdminDto> LineUnits { get; } = [];

    public ObservableCollection<PaymentMethodDto> PaymentMethods { get; } = [];

    public ObservableCollection<PurchaseRefundOption> ReturnRefundOptions { get; } = [];

    public ObservableCollection<PurchaseReturnRow> PurchaseReturns { get; } = [];

    public ObservableCollection<PurchaseLineDraft> DraftLines { get; } = [];

    public ObservableCollection<PurchaseDetailItemRow> DetailItems { get; } = [];

    public ObservableCollection<PurchasePaymentRow> DetailPayments { get; } = [];

    public ObservableCollection<PurchaseReturnLineDraft> ReturnLines { get; } = [];

    [ObservableProperty]
    private string _searchText = string.Empty;

    partial void OnSearchTextChanged(string value) => ProjectPurchases();

    [ObservableProperty]
    private bool _hasNoPurchases = true;

    [ObservableProperty]
    private PurchaseRow? _selectedPurchaseRow;

    partial void OnSelectedPurchaseRowChanged(PurchaseRow? value)
    {
        if (_suppressSelection || value is null)
        {
            return;
        }

        var purchaseId = value.Id;
        _ = RunAsync(() => LoadPurchaseDetailCoreAsync(purchaseId));
    }

    [ObservableProperty]
    private bool _isEditorOpen;

    [ObservableProperty]
    private SupplierDto? _selectedSupplier;

    [ObservableProperty]
    private string _supplierInvoiceNumber = string.Empty;

    [ObservableProperty]
    private string _purchaseNotes = string.Empty;

    [ObservableProperty]
    private ProductDto? _selectedLineProduct;

    partial void OnSelectedLineProductChanged(ProductDto? value)
    {
        LineUnits.Clear();
        if (value is not null && _productUnits.TryGetValue(value.Id, out var units))
        {
            foreach (var unit in units) LineUnits.Add(unit);
            SelectedLineUnit = units.FirstOrDefault(item => item.IsDefaultPurchaseUnit) ?? units.FirstOrDefault();
        }
        else SelectedLineUnit = null;
        UpdatePurchaseUnitCost();
    }

    [ObservableProperty]
    private ProductUnitAdminDto? _selectedLineUnit;

    partial void OnSelectedLineUnitChanged(ProductUnitAdminDto? value) => UpdatePurchaseUnitCost();

    private void UpdatePurchaseUnitCost()
    {
        if (SelectedLineProduct is { } product && SelectedLineUnit is { } unit)
        {
            var numerator = (Int128)product.AverageCostPaisa * unit.ConversionNumerator;
            LineUnitCostText = Formatters.InputMoney((long)((numerator + unit.ConversionDenominator / 2) / unit.ConversionDenominator));
        }
        else if (SelectedLineProduct is { } fallbackProduct) LineUnitCostText = Formatters.InputMoney(fallbackProduct.AverageCostPaisa);
    }

    [ObservableProperty]
    private string _lineQuantityText = "1";

    [ObservableProperty]
    private string _lineUnitCostText = string.Empty;

    [ObservableProperty]
    private string _lineDiscountText = "0";

    [ObservableProperty]
    private string _lineBatchNumber = string.Empty;

    [ObservableProperty]
    private string _lineManufacturingDate = string.Empty;

    [ObservableProperty]
    private string _lineExpiryDate = string.Empty;

    [ObservableProperty]
    private string _invoiceDiscountText = "0";

    partial void OnInvoiceDiscountTextChanged(string value) => RecalculatePreview();

    [ObservableProperty]
    private PaymentMethodDto? _selectedPaymentMethod;

    [ObservableProperty]
    private string _paidAmountText = "0";

    [ObservableProperty]
    private string _paymentReference = string.Empty;

    [ObservableProperty]
    private string _previewGross = "Rs 0.00";

    [ObservableProperty]
    private string _previewDiscounts = "Rs 0.00";

    [ObservableProperty]
    private string _previewTotal = "Rs 0.00";

    [ObservableProperty]
    private bool _hasDraftLines;

    [ObservableProperty]
    private bool _hasNoSuppliers = true;

    [ObservableProperty]
    private bool _hasPurchaseDetail;

    [ObservableProperty] private bool _canReturnPurchase;

    [ObservableProperty] private string _purchaseReturnReason = string.Empty;

    [ObservableProperty] private string _purchaseReturnNotes = string.Empty;

    [ObservableProperty] private string _lastPurchaseReturn = string.Empty;

    [ObservableProperty] private PurchaseRefundOption? _selectedReturnRefundOption;

    [ObservableProperty] private string _purchaseReturnRefundAmount = string.Empty;

    [ObservableProperty] private string _purchaseReturnRefundReference = string.Empty;

    [ObservableProperty] private string _purchaseReturnNegotiatedCredit = string.Empty;

    [ObservableProperty] private bool _hasPurchaseReturns;

    [ObservableProperty] private PurchaseReturnRow? _selectedPurchaseReturn;

    partial void OnSelectedPurchaseReturnChanged(PurchaseReturnRow? value) =>
        OnPropertyChanged(nameof(CanReversePurchaseReturn));

    public bool CanReversePurchaseReturn => SelectedPurchaseReturn?.CanReverse == true;

    [ObservableProperty] private string _purchaseReturnReversalReason = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoPayments))]
    private bool _hasPayments;

    public bool HasNoPayments => !HasPayments;

    [ObservableProperty]
    private string _detailDocument = string.Empty;

    [ObservableProperty]
    private string _detailDate = string.Empty;

    [ObservableProperty]
    private string _detailSupplier = string.Empty;

    [ObservableProperty]
    private string _detailInvoiceNumber = string.Empty;

    [ObservableProperty]
    private string _detailStatus = string.Empty;

    [ObservableProperty]
    private string _detailGross = string.Empty;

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
    private string _detailCredit = string.Empty;

    [ObservableProperty]
    private string _detailNotes = string.Empty;

    public override Task LoadAsync() => RunAsync(async () =>
    {
        await ReloadMasterDataAsync();
        _purchases = await Api.GetPurchasesAsync();
        ProjectPurchases();
        if (_detail is not null)
        {
            SelectPurchaseRow(_detail.Id);
            await LoadPurchaseDetailCoreAsync(_detail.Id);
        }
        else
        {
            ClearDetail();
        }
    });

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private Task SubmitPurchaseReturnAsync() => RunAsync(async () =>
    {
        if (_detail is null || !CanReturnPurchase) return;
        var selected = new List<PurchaseReturnLineRequest>();
        foreach (var line in ReturnLines)
        {
            if (!Formatters.TryParseQuantity(line.QuantityText, out var quantity) || quantity < 0 || quantity > line.ReturnableQuantityMilli)
            {
                ShowErrorKey("Purchases.ReturnQuantityInvalid", line.ProductName, line.ReturnableText);
                return;
            }
            if (quantity > 0) selected.Add(new PurchaseReturnLineRequest(line.PurchaseItemId, quantity));
        }
        if (selected.Count == 0)
        {
            ShowErrorKey("Purchases.ReturnNothingSelected");
            return;
        }
        var refundMethodId = SelectedReturnRefundOption?.MethodId;
        long? refundAmount = null;
        if (!string.IsNullOrWhiteSpace(PurchaseReturnRefundAmount))
        {
            if (refundMethodId is null)
            {
                ShowErrorKey("Validation.RefundMethodRequired");
                return;
            }

            if (!Formatters.TryParseMoney(PurchaseReturnRefundAmount, out var parsedRefund) || parsedRefund <= 0)
            {
                ShowErrorKey("Validation.AmountInvalid");
                return;
            }

            refundAmount = parsedRefund;
        }

        var refundReference = string.IsNullOrWhiteSpace(PurchaseReturnRefundReference)
            ? null
            : PurchaseReturnRefundReference.Trim();
        if (refundMethodId is null && refundReference is not null)
        {
            ShowErrorKey("Validation.RefundMethodRequired");
            return;
        }

        long? negotiatedCredit = null;
        if (!string.IsNullOrWhiteSpace(PurchaseReturnNegotiatedCredit))
        {
            if (!Formatters.TryParseMoney(PurchaseReturnNegotiatedCredit, out var parsedCredit) || parsedCredit <= 0)
            {
                ShowErrorKey("Validation.AmountInvalid");
                return;
            }

            negotiatedCredit = parsedCredit;
        }

        var purchaseId = _detail.Id;
        var result = await Api.CreatePurchaseReturnAsync(purchaseId, new CreatePurchaseReturnRequest(purchaseId, selected,
            string.IsNullOrWhiteSpace(PurchaseReturnReason) ? "Supplier goods return" : PurchaseReturnReason.Trim(),
            string.IsNullOrWhiteSpace(PurchaseReturnNotes) ? null : PurchaseReturnNotes.Trim(),
            refundMethodId,
            refundAmount,
            refundReference,
            negotiatedCredit));
        LastPurchaseReturn = $"{result.DocumentNumber} · {Formatters.Money(result.GrandTotalPaisa)}";
        PurchaseReturnReason = string.Empty;
        PurchaseReturnNotes = string.Empty;
        PurchaseReturnRefundAmount = string.Empty;
        PurchaseReturnRefundReference = string.Empty;
        PurchaseReturnNegotiatedCredit = string.Empty;
        _purchases = await Api.GetPurchasesAsync();
        ProjectPurchases();
        SelectPurchaseRow(purchaseId);
        await LoadPurchaseDetailCoreAsync(purchaseId);
        NotifyDataChanged();
        ShowStatusKey("Purchases.ReturnPosted", result.DocumentNumber, Formatters.Money(result.GrandTotalPaisa));
    });

    [RelayCommand]
    private Task ReversePurchaseReturnAsync() => RunAsync(async () =>
    {
        if (_detail is null || SelectedPurchaseReturn is not { CanReverse: true } selected)
        {
            return;
        }

        var purchaseId = _detail.Id;
        var result = await Api.ReversePurchaseReturnAsync(selected.Id, new ReversePurchaseReturnRequest(
            string.IsNullOrWhiteSpace(PurchaseReturnReversalReason)
                ? "Purchase return reversal"
                : PurchaseReturnReversalReason.Trim()));
        PurchaseReturnReversalReason = string.Empty;
        _purchases = await Api.GetPurchasesAsync();
        ProjectPurchases();
        SelectPurchaseRow(purchaseId);
        await LoadPurchaseDetailCoreAsync(purchaseId);
        NotifyDataChanged();
        ShowStatusKey("Purchases.ReturnReversed", result.DocumentNumber);
    });

    [RelayCommand]
    private void NewPurchase()
    {
        ClearMessages();
        IsEditorOpen = true;
        ResetEditor();
        OnPropertyChanged(nameof(SelectedSupplier));
    }

    [RelayCommand]
    private void CancelEdit()
    {
        IsEditorOpen = false;
        ClearMessages();
    }

    [RelayCommand]
    private void AddLine()
    {
        if (SelectedLineProduct is null)
        {
            ShowErrorKey("Validation.ProductRequired");
            return;
        }

        if (SelectedLineUnit is null)
        {
            ShowErrorKey("Purchases.UnitRequired");
            return;
        }

        if (!Formatters.TryParseQuantity(LineQuantityText, out var quantity) || quantity <= 0)
        {
            ShowErrorKey("Validation.QuantityInvalid");
            return;
        }

        if (!Formatters.TryParseMoney(LineUnitCostText, out var unitCost))
        {
            ShowErrorKey("Validation.PriceInvalid");
            return;
        }

        var discountText = string.IsNullOrWhiteSpace(LineDiscountText) ? "0" : LineDiscountText;
        if (!Formatters.TryParseMoney(discountText, out var discount))
        {
            ShowErrorKey("Validation.AmountInvalid");
            return;
        }

        var gross = Formatters.QuantityTimesPrice(quantity, unitCost);
        if (discount > gross)
        {
            ShowErrorKey("Error.discount_invalid");
            return;
        }

        if (!TryParseOptionalDate(LineManufacturingDate, out var manufacturingDate)
            || !TryParseOptionalDate(LineExpiryDate, out var expiryDate))
        {
            ShowErrorKey("Validation.DateInvalid");
            return;
        }

        var batchNumber = string.IsNullOrWhiteSpace(LineBatchNumber) ? null : LineBatchNumber.Trim();
        if (SelectedLineProduct.IsBatchTracked)
        {
            if (batchNumber is null)
            {
                ShowErrorKey("Validation.BatchNumberRequired");
                return;
            }

            if (SelectedLineProduct.IsExpiryTracked && expiryDate is null)
            {
                ShowErrorKey("Validation.ExpiryDateRequired");
                return;
            }
        }

        DraftLines.Add(new PurchaseLineDraft(
            SelectedLineProduct.Id,
            SelectedLineUnit.Id,
            SelectedLineProduct.Name,
            SelectedLineUnit.UnitName,
            quantity,
            unitCost,
            discount,
            SelectedLineProduct.TaxRateBasisPoints,
            batchNumber,
            manufacturingDate,
            expiryDate,
            RemoveDraftLine));
        ClearMessages();
        LineQuantityText = "1";
        LineDiscountText = "0";
        LineBatchNumber = string.Empty;
        LineManufacturingDate = string.Empty;
        LineExpiryDate = string.Empty;
        RecalculatePreview();
    }

    [RelayCommand]
    private async Task PostPurchaseAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (SelectedSupplier is null)
        {
            ShowErrorKey("Validation.SupplierRequired");
            return;
        }

        if (DraftLines.Count == 0)
        {
            ShowErrorKey("Purchases.NoLines");
            return;
        }

        var invoiceDiscountText = string.IsNullOrWhiteSpace(InvoiceDiscountText) ? "0" : InvoiceDiscountText;
        if (!Formatters.TryParseMoney(invoiceDiscountText, out var invoiceDiscount))
        {
            ShowErrorKey("Validation.AmountInvalid");
            return;
        }

        var discountedGoods = DraftLines.Sum(item => item.GrossPaisa - item.LineDiscountPaisa);
        if (invoiceDiscount > discountedGoods)
        {
            ShowErrorKey("Error.discount_invalid");
            return;
        }

        var paidText = string.IsNullOrWhiteSpace(PaidAmountText) ? "0" : PaidAmountText;
        if (!Formatters.TryParseMoney(paidText, out var paidAmount))
        {
            ShowErrorKey("Validation.AmountInvalid");
            return;
        }

        if (paidAmount > 0 && SelectedPaymentMethod is null)
        {
            ShowErrorKey("Validation.PaymentMethodRequired");
            return;
        }

        var supplierId = SelectedSupplier.Id;
        var lines = DraftLines
            .Select(item => new PurchaseLineRequest(
                item.ProductId,
                item.ProductUnitId,
                item.QuantityMilli,
                item.UnitCostPaisa,
                item.LineDiscountPaisa,
                item.BatchNumber,
                item.ExpiryDate,
                item.ManufacturingDate))
            .ToList();
        var payments = paidAmount > 0
            ? new List<TenderRequest>
            {
                new(
                    SelectedPaymentMethod!.Id,
                    paidAmount,
                    null,
                    string.IsNullOrWhiteSpace(PaymentReference) ? null : PaymentReference.Trim())
            }
            : [];
        var request = new CreatePurchaseRequest(
            supplierId,
            string.IsNullOrWhiteSpace(SupplierInvoiceNumber) ? null : SupplierInvoiceNumber.Trim(),
            lines,
            invoiceDiscount,
            payments,
            string.IsNullOrWhiteSpace(PurchaseNotes) ? null : PurchaseNotes.Trim());

        await RunAsync(async () =>
        {
            var posted = await Api.CreatePurchaseAsync(request);
            _purchases = await Api.GetPurchasesAsync();
            await ReloadMasterDataAsync();
            ProjectPurchases();
            SelectPurchaseRow(posted.Id);
            await LoadPurchaseDetailCoreAsync(posted.Id);
            IsEditorOpen = false;
            ResetEditor();
            NotifyDataChanged();
            ShowStatusKey("Purchases.PostedSuccess", posted.DocumentNumber, Formatters.Money(posted.GrandTotalPaisa), Formatters.Money(posted.CreditPaisa));
        });
    }

    protected override void OnLanguageChanged()
    {
        PopulateReturnRefundOptions(SelectedReturnRefundOption?.MethodId);
        ProjectPurchases();
        if (_detail is not null)
        {
            ProjectDetail();
        }
    }

    private async Task ReloadMasterDataAsync()
    {
        var bootstrap = await Api.GetBootstrapAsync();
        var products = await Api.GetProductsAsync();
        var supplierId = SelectedSupplier?.Id;
        var productId = SelectedLineProduct?.Id;
        var methodId = SelectedPaymentMethod?.Id;

        Suppliers.Clear();
        foreach (var supplier in bootstrap.Suppliers.Where(item => item.IsActive))
        {
            Suppliers.Add(supplier);
        }

        HasNoSuppliers = Suppliers.Count == 0;
        SelectedSupplier = Suppliers.FirstOrDefault(item => item.Id == supplierId);

        Products.Clear();
        foreach (var product in products.Where(item => item.IsActive))
        {
            Products.Add(product);
        }

        _productUnits.Clear();
        foreach (var product in Products) _productUnits[product.Id] = await Api.GetProductUnitsAsync(product.Id);

        SelectedLineProduct = Products.FirstOrDefault(item => item.Id == productId);

        PaymentMethods.Clear();
        foreach (var method in bootstrap.PaymentMethods)
        {
            PaymentMethods.Add(method);
        }

        SelectedPaymentMethod = PaymentMethods.FirstOrDefault(item => item.Id == methodId)
            ?? FindDefaultCashPayment(PaymentMethods);
        PopulateReturnRefundOptions(SelectedReturnRefundOption?.MethodId);
    }

    private void PopulateReturnRefundOptions(Guid? preferredMethodId)
    {
        ReturnRefundOptions.Clear();
        ReturnRefundOptions.Add(new PurchaseRefundOption(null, Loc.Get("Purchases.RefundToCredit")));
        foreach (var method in PaymentMethods)
        {
            ReturnRefundOptions.Add(new PurchaseRefundOption(method.Id, method.Name));
        }

        SelectedReturnRefundOption = ReturnRefundOptions.FirstOrDefault(item => item.MethodId == preferredMethodId)
            ?? ReturnRefundOptions[0];
    }

    private async Task LoadPurchaseDetailCoreAsync(Guid purchaseId)
    {
        _detail = await Api.GetPurchaseAsync(purchaseId);
        _purchaseReturns = await Api.GetPurchaseReturnsAsync();
        ProjectDetail();
    }

    private void ProjectPurchases()
    {
        var search = SearchText.Trim();
        _suppressSelection = true;
        SelectedPurchaseRow = null;
        Purchases.Clear();
        foreach (var item in _purchases)
        {
            var invoice = item.SupplierInvoiceNumber ?? "-";
            if (search.Length > 0
                && !item.DocumentNumber.Contains(search, StringComparison.OrdinalIgnoreCase)
                && !item.SupplierName.Contains(search, StringComparison.OrdinalIgnoreCase)
                && !invoice.Contains(search, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Purchases.Add(new PurchaseRow(
                item.Id,
                item.DocumentNumber,
                Formatters.DateTime(item.PurchaseDateUtc),
                item.SupplierName,
                invoice,
                Formatters.Money(item.GrandTotalPaisa),
                Formatters.Money(item.PaidTotalPaisa),
                Formatters.Money(item.CreditPaisa),
                DisplayText.Status(item.Status),
                item.ItemCount.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        _suppressSelection = false;
        HasNoPurchases = Purchases.Count == 0;
        if (_detail is not null)
        {
            SelectPurchaseRow(_detail.Id);
        }
    }

    private void SelectPurchaseRow(Guid id)
    {
        var row = Purchases.FirstOrDefault(item => item.Id == id);
        _suppressSelection = true;
        SelectedPurchaseRow = row;
        _suppressSelection = false;
    }

    private void ProjectDetail()
    {
        var detail = _detail;
        if (detail is null)
        {
            return;
        }

        HasPurchaseDetail = true;
        DetailDocument = detail.DocumentNumber;
        DetailDate = Formatters.DateTime(detail.PurchaseDateUtc);
        DetailSupplier = detail.SupplierName;
        DetailInvoiceNumber = string.IsNullOrWhiteSpace(detail.SupplierInvoiceNumber) ? "-" : detail.SupplierInvoiceNumber;
        DetailStatus = DisplayText.Status(detail.Status);
        DetailGross = Formatters.Money(detail.GrossTotalPaisa);
        DetailLineDiscount = Formatters.Money(detail.LineDiscountTotalPaisa);
        DetailInvoiceDiscount = Formatters.Money(detail.InvoiceDiscountPaisa);
        DetailTax = Formatters.Money(detail.TaxTotalPaisa);
        DetailGrandTotal = Formatters.Money(detail.GrandTotalPaisa);
        DetailPaid = Formatters.Money(detail.PaidTotalPaisa);
        DetailCredit = Formatters.Money(detail.CreditPaisa);
        DetailNotes = string.IsNullOrWhiteSpace(detail.Notes) ? "-" : detail.Notes;

        DetailItems.Clear();
        ReturnLines.Clear();
        foreach (var item in detail.Items)
        {
            DetailItems.Add(new PurchaseDetailItemRow(
                item.ProductName,
                Formatters.QuantityWithUnit(item.QuantityMilli, item.UnitName),
                Formatters.Money(item.UnitCostPaisa),
                Formatters.Money(item.LineDiscountPaisa),
                Formatters.Money(item.TaxPaisa),
                Formatters.Money(item.LineTotalPaisa)));
            if (item.ReturnableQuantityMilli > 0) ReturnLines.Add(new PurchaseReturnLineDraft(item));
        }

        DetailPayments.Clear();
        foreach (var payment in detail.Payments)
        {
            DetailPayments.Add(new PurchasePaymentRow(
                payment.DocumentNumber,
                payment.MethodName,
                Formatters.Money(payment.AmountPaisa),
                string.IsNullOrWhiteSpace(payment.ReferenceNumber) ? "-" : payment.ReferenceNumber,
                Formatters.DateTime(payment.PaidAtUtc)));
        }

        HasPayments = DetailPayments.Count > 0;
        CanReturnPurchase = string.Equals(detail.Status, "Posted", StringComparison.OrdinalIgnoreCase) && ReturnLines.Count > 0;

        var selectedReturnId = SelectedPurchaseReturn?.Id;
        PurchaseReturns.Clear();
        foreach (var item in _purchaseReturns.Where(item => item.OriginalPurchaseId == detail.Id))
        {
            PurchaseReturns.Add(new PurchaseReturnRow(
                item.Id,
                item.DocumentNumber,
                Formatters.DateTime(item.ReturnDateUtc),
                Formatters.Money(item.GrandTotalPaisa),
                Formatters.Money(item.RefundReceivedPaisa),
                Formatters.Money(item.CreditPaisa),
                DisplayText.Status(item.Status),
                string.Equals(item.Status, "Posted", StringComparison.OrdinalIgnoreCase) && !item.IsReversal));
        }

        SelectedPurchaseReturn = PurchaseReturns.FirstOrDefault(item => item.Id == selectedReturnId);
        HasPurchaseReturns = PurchaseReturns.Count > 0;
    }

    private void ClearDetail()
    {
        _detail = null;
        _purchaseReturns = [];
        HasPurchaseDetail = false;
        CanReturnPurchase = false;
        HasPayments = false;
        HasPurchaseReturns = false;
        PurchaseReturns.Clear();
        SelectedPurchaseReturn = null;
        DetailItems.Clear();
        ReturnLines.Clear();
        DetailPayments.Clear();
    }

    private void RemoveDraftLine(PurchaseLineDraft draft)
    {
        DraftLines.Remove(draft);
        RecalculatePreview();
    }

    private void ResetEditor()
    {
        DraftLines.Clear();
        SelectedSupplier = null;
        SupplierInvoiceNumber = string.Empty;
        PurchaseNotes = string.Empty;
        SelectedLineProduct = null;
        LineQuantityText = "1";
        LineUnitCostText = string.Empty;
        LineDiscountText = "0";
        LineBatchNumber = string.Empty;
        LineManufacturingDate = string.Empty;
        LineExpiryDate = string.Empty;
        InvoiceDiscountText = "0";
        PaidAmountText = "0";
        PaymentReference = string.Empty;
        if (PaymentMethods.Count > 0)
        {
            SelectedPaymentMethod = FindDefaultCashPayment(PaymentMethods);
        }

        RecalculatePreview();
    }

    private void RecalculatePreview()
    {
        long gross = 0;
        long lineDiscounts = 0;
        long tax = 0;
        foreach (var line in DraftLines)
        {
            gross += line.GrossPaisa;
            lineDiscounts += line.LineDiscountPaisa;
            tax += line.TaxPaisa;
        }

        var invoiceDiscount = 0L;
        if (!string.IsNullOrWhiteSpace(InvoiceDiscountText))
        {
            Formatters.TryParseMoney(InvoiceDiscountText, out invoiceDiscount);
        }

        var totalDiscount = lineDiscounts + invoiceDiscount;
        var total = Math.Max(0, gross - totalDiscount + tax);
        PreviewGross = Formatters.Money(gross);
        PreviewDiscounts = Formatters.Money(totalDiscount);
        PreviewTotal = Formatters.Money(total);
        HasDraftLines = DraftLines.Count > 0;
    }

    private static bool TryParseOptionalDate(string value, out DateOnly? date)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            date = null;
            return true;
        }

        if (DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var parsed))
        {
            date = parsed;
            return true;
        }

        date = null;
        return false;
    }
}
