using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Desktop.Services;
using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record HeldSaleOption(Guid Id, string Label);

public sealed partial class PosProductRow : ObservableObject
{
    private readonly Action<ProductDto> _add;

    public PosProductRow(ProductDto product, Action<ProductDto> add)
    {
        Product = product;
        _add = add;
    }

    public ProductDto Product { get; }

    public string Name => DisplayText.ProductName(Product);

    public string Sku => Product.Sku;

    public string PriceText => Formatters.Money(Product.SalePricePaisa);

    public string StockText => Formatters.QuantityWithUnit(Product.StockQuantityMilli, Product.UnitSymbol);

    public bool CanAdd => Product.IsActive && Product.StockQuantityMilli > 0;

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add() => _add(Product);
}

public sealed partial class CartLineViewModel : ObservableObject
{
    private readonly Action _changed;
    private readonly Action<CartLineViewModel> _remove;
    private bool _suppressChange;

    public CartLineViewModel(ProductDto product, IReadOnlyList<ProductUnitAdminDto> units, ProductUnitAdminDto? selectedUnit, bool isMeasured, Action changed, Action<CartLineViewModel> remove)
    {
        ProductId = product.Id;
        ProductName = DisplayText.ProductName(product);
        _changed = changed;
        _remove = remove;
        Units = units.ToArray();
        _suppressChange = true;
        SelectedUnit = selectedUnit ?? Units.FirstOrDefault(item => item.IsDefaultSaleUnit) ?? Units.FirstOrDefault();
        _suppressChange = false;
        TaxRateBasisPoints = product.TaxRateBasisPoints;
        CanConvertByPrice = isMeasured;
    }

    public Guid ProductId { get; }

    public string ProductName { get; }

    public IReadOnlyList<ProductUnitAdminDto> Units { get; }

    [ObservableProperty]
    private ProductUnitAdminDto? _selectedUnit;

    partial void OnSelectedUnitChanged(ProductUnitAdminDto? value)
    {
        if (_suppressChange)
        {
            return;
        }

        _suppressChange = true;
        UnitPriceOverrideText = string.Empty;
        _suppressChange = false;
        OnPropertyChanged(nameof(UnitName));
        OnPropertyChanged(nameof(BaseUnitPricePaisa));
        OnPropertyChanged(nameof(UnitPricePaisa));
        OnPropertyChanged(nameof(UnitPriceText));
        OnPropertyChanged(nameof(PriceOverrideInvalid));
        OnPropertyChanged(nameof(HasUnitPriceOverride));
        OnPropertyChanged(nameof(LineTotalText));
        _changed();
    }

    public string UnitName => SelectedUnit?.UnitName ?? "Unit";

    public long BaseUnitPricePaisa => SelectedUnit?.SalePricePaisa ?? 0;

    [ObservableProperty]
    private string _unitPriceOverrideText = string.Empty;

    partial void OnUnitPriceOverrideTextChanged(string value)
    {
        if (_suppressChange)
        {
            return;
        }

        OnPropertyChanged(nameof(UnitPricePaisa));
        OnPropertyChanged(nameof(UnitPriceText));
        OnPropertyChanged(nameof(PriceOverrideInvalid));
        OnPropertyChanged(nameof(HasUnitPriceOverride));
        OnPropertyChanged(nameof(LineTotalText));
        _changed();
    }

    public bool TryGetEffectiveUnitPrice(out long price)
    {
        var overrideText = UnitPriceOverrideText?.Trim() ?? string.Empty;
        if (overrideText.Length == 0)
        {
            price = BaseUnitPricePaisa;
            return true;
        }

        return Formatters.TryParseMoney(overrideText, out price);
    }

    public long UnitPricePaisa => TryGetEffectiveUnitPrice(out var price) ? price : BaseUnitPricePaisa;

    public bool PriceOverrideInvalid => !TryGetEffectiveUnitPrice(out _) || UnitPricePaisa < 0;

    public bool HasUnitPriceOverride => !PriceOverrideInvalid && UnitPricePaisa != BaseUnitPricePaisa;

    public int TaxRateBasisPoints { get; }

    public string UnitPriceText => Formatters.Money(UnitPricePaisa);

    public bool CanConvertByPrice { get; }

    [ObservableProperty]
    private string _amountToConvertText = string.Empty;

    [RelayCommand]
    private void ApplyAmountToQuantity()
    {
        if (UnitPricePaisa <= 0 || !Formatters.TryParseMoney(AmountToConvertText, out var amount) || amount <= 0) return;
        QuantityText = Formatters.InputQuantity(QuantityMath.ToQuantityMilliFromAmount(amount, UnitPricePaisa));
    }

    public long QuantityMilli => Formatters.TryParseQuantity(QuantityText, out var value) ? value : 0;

    public long LineDiscountPaisa => Formatters.TryParseMoney(LineDiscountText, out var value) ? value : 0;

    public long GrossPaisa => Formatters.QuantityTimesPrice(QuantityMilli, UnitPricePaisa);

    public long NetPaisa => Math.Max(0, GrossPaisa - LineDiscountPaisa);

    public long TaxPaisa
    {
        get
        {
            var product = (Int128)NetPaisa * TaxRateBasisPoints;
            return (long)((product + 5000) / 10000);
        }
    }

    public long LineTotalPaisa => NetPaisa + TaxPaisa;

    public string LineTotalText => Formatters.Money(LineTotalPaisa);

    public bool DiscountExceedsGross => LineDiscountPaisa > GrossPaisa;

    [ObservableProperty]
    private string _quantityText = "1";

    partial void OnQuantityTextChanged(string value)
    {
        OnPropertyChanged(nameof(LineTotalText));
        _changed();
    }

    [ObservableProperty]
    private string _lineDiscountText = "0";

    partial void OnLineDiscountTextChanged(string value)
    {
        OnPropertyChanged(nameof(LineTotalText));
        _changed();
    }

    public void IncrementQuantity()
    {
        QuantityText = Formatters.InputQuantity(QuantityMilli + 1000);
    }

    [RelayCommand]
    private void Remove() => _remove(this);
}

public sealed partial class TenderViewModel : ObservableObject
{
    private readonly Action<TenderViewModel, bool> _changed;
    private readonly Action<TenderViewModel> _remove;
    private bool _silent;

    public TenderViewModel(
        ObservableCollection<PaymentMethodDto> methods,
        PaymentMethodDto? selectedMethod,
        Action<TenderViewModel, bool> changed,
        Action<TenderViewModel> remove)
    {
        Methods = methods;
        _changed = changed;
        _remove = remove;
        _silent = true;
        SelectedMethod = selectedMethod;
        _silent = false;
    }

    public ObservableCollection<PaymentMethodDto> Methods { get; }

    [ObservableProperty]
    private PaymentMethodDto? _selectedMethod;

    partial void OnSelectedMethodChanged(PaymentMethodDto? value)
    {
        OnPropertyChanged(nameof(IsCashDrawer));
        OnPropertyChanged(nameof(RequiresReference));
        if (!_silent)
        {
            if (value?.IsCashDrawer != true)
            {
                _silent = true;
                TenderedText = string.Empty;
                _silent = false;
            }

            _changed(this, false);
        }
    }

    public bool IsCashDrawer => SelectedMethod?.IsCashDrawer ?? false;

    public bool RequiresReference => SelectedMethod?.RequiresReference ?? false;

    [ObservableProperty]
    private string _amountText = string.Empty;

    partial void OnAmountTextChanged(string value)
    {
        if (!_silent)
        {
            _changed(this, true);
        }
    }

    [ObservableProperty]
    private string _tenderedText = string.Empty;

    partial void OnTenderedTextChanged(string value)
    {
        if (!_silent)
        {
            _changed(this, false);
        }
    }

    [ObservableProperty]
    private string _referenceText = string.Empty;

    [ObservableProperty]
    private bool _canRemove;

    public long AmountPaisa => Formatters.TryParseMoney(AmountText, out var value) ? value : 0;

    public bool TryGetTendered(out long? tendered)
    {
        tendered = null;
        if (string.IsNullOrWhiteSpace(TenderedText))
        {
            return true;
        }

        if (!Formatters.TryParseMoney(TenderedText, out var value))
        {
            return false;
        }

        tendered = value;
        return true;
    }

    public void SetAmountSilently(long paisa)
    {
        _silent = true;
        AmountText = Formatters.InputMoney(paisa);
        _silent = false;
    }

    [RelayCommand]
    private void Remove() => _remove(this);
}

public partial class PosViewModel : PageViewModel
{
    private IReadOnlyList<ProductDto> _products = [];
    private readonly Dictionary<Guid, IReadOnlyList<ProductUnitAdminDto>> _productUnits = [];
    private BootstrapDto? _bootstrap;
    private SaleDetailDto? _lastSale;
    private string _storeName = string.Empty;
    private bool _autoFillTender = true;
    private bool _updatingTenders;
    private bool _suppressCustomerSelection;
    private Guid? _activeHeldSaleId;

    public PosViewModel(ApiClient api)
        : base(api)
    {
    }

    public override string PageTitleKey => "Pos.Title";

    public ObservableCollection<PosProductRow> Products { get; } = [];

    public ObservableCollection<CustomerOption> Customers { get; } = [];

    public ObservableCollection<CartLineViewModel> CartLines { get; } = [];

    public ObservableCollection<TenderViewModel> Tenders { get; } = [];

    public ObservableCollection<PaymentMethodDto> PaymentMethods { get; } = [];

    public ObservableCollection<HeldSaleOption> HeldSales { get; } = [];

    [ObservableProperty]
    private HeldSaleOption? _selectedHeldSale;

    [ObservableProperty]
    private string _productSearchText = string.Empty;

    [ObservableProperty]
    private string _barcodeText = string.Empty;

    partial void OnProductSearchTextChanged(string value) => ProjectProducts();

    [ObservableProperty]
    private bool _hasNoProducts;

    [ObservableProperty]
    private CustomerOption? _selectedCustomer;

    partial void OnSelectedCustomerChanged(CustomerOption? value)
    {
        if (!_suppressCustomerSelection)
        {
            RecalculateTotals();
        }
    }

    [ObservableProperty]
    private string _invoiceDiscountText = "0";

    partial void OnInvoiceDiscountTextChanged(string value) => RecalculateTotals();

    [ObservableProperty]
    private string _saleNotes = string.Empty;

    [ObservableProperty]
    private bool _hasCartLines;

    [ObservableProperty]
    private bool _hasTenders;

    [ObservableProperty]
    private string _subtotalText = "Rs 0.00";

    [ObservableProperty]
    private string _discountText = "Rs 0.00";

    [ObservableProperty]
    private string _taxText = "Rs 0.00";

    [ObservableProperty]
    private string _grandTotalText = "Rs 0.00";

    [ObservableProperty]
    private string _paidText = "Rs 0.00";

    [ObservableProperty]
    private string _advanceAppliedText = "Rs 0.00";

    [ObservableProperty]
    private string _creditText = "Rs 0.00";

    [ObservableProperty]
    private string _changeText = "Rs 0.00";

    [ObservableProperty]
    private string _advanceAvailableText = "Rs 0.00";

    [ObservableProperty]
    private bool _receiptVisible;

    [ObservableProperty]
    private string _receiptText = string.Empty;

    public override Task LoadAsync() => RunAsync(async () =>
    {
        _bootstrap = await Api.GetBootstrapAsync();
        _storeName = _bootstrap.Store.StoreName;
        if (PaymentMethods.Count == 0)
        {
            foreach (var method in _bootstrap.PaymentMethods)
            {
                PaymentMethods.Add(method);
            }
        }

        RebuildCustomers();
        _products = await Api.GetProductsAsync();
        _productUnits.Clear();
        foreach (var product in _products.Where(item => item.IsActive))
        {
            _productUnits[product.Id] = await Api.GetProductUnitsAsync(product.Id);
        }
        await ReloadHeldSalesAsync();
        ProjectProducts();
        if (Tenders.Count == 0)
        {
            ResetTenders();
        }

        RecalculateTotals();
    });

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private void ClearCart()
    {
        _activeHeldSaleId = null;
        CartLines.Clear();
        _autoFillTender = true;
        ResetTenders();
        InvoiceDiscountText = "0";
        SaleNotes = string.Empty;
        ClearMessages();
        RecalculateTotals();
    }

    [RelayCommand]
    private void AddTender()
    {
        var tender = CreateTender(SelectedDefaultMethod());
        Tenders.Add(tender);
        _autoFillTender = false;
        UpdateTenderRemovalState();
        RecalculateTotals();
    }

    [RelayCommand]
    private void DismissReceipt()
    {
        ReceiptVisible = false;
        _lastSale = null;
    }

    [RelayCommand]
    private async Task SubmitSaleAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (CartLines.Count == 0)
        {
            ShowErrorKey("Error.empty_cart");
            return;
        }

        var lines = new List<SaleLineRequest>();
        long subtotal = 0;
        long lineDiscountTotal = 0;
        long taxTotal = 0;
        foreach (var line in CartLines)
        {
            if (line.QuantityMilli <= 0)
            {
                ShowErrorKey("Error.quantity_invalid");
                return;
            }

            if (line.PriceOverrideInvalid)
            {
                ShowErrorKey("Validation.PriceInvalid");
                return;
            }

            if (line.DiscountExceedsGross)
            {
                ShowErrorKey("Error.discount_invalid");
                return;
            }

            if (line.GrossPaisa == long.MaxValue)
            {
                ShowErrorKey("Error.amount_invalid");
                return;
            }

            lines.Add(new SaleLineRequest(line.ProductId, line.SelectedUnit?.Id, line.QuantityMilli,
                line.HasUnitPriceOverride ? line.UnitPricePaisa : null, line.LineDiscountPaisa));
            subtotal += line.GrossPaisa;
            lineDiscountTotal += line.LineDiscountPaisa;
            taxTotal += line.TaxPaisa;
        }

        var discountText = string.IsNullOrWhiteSpace(InvoiceDiscountText) ? "0" : InvoiceDiscountText;
        if (!Formatters.TryParseMoney(discountText, out var invoiceDiscount))
        {
            ShowErrorKey("Error.discount_invalid");
            return;
        }

        if (invoiceDiscount > subtotal - lineDiscountTotal)
        {
            ShowErrorKey("Error.discount_invalid");
            return;
        }

        var grandTotal = subtotal - lineDiscountTotal - invoiceDiscount + taxTotal;
        var payments = new List<TenderRequest>();
        long submittedTotal = 0;
        foreach (var tender in Tenders)
        {
            // Blank or zero payment rows are ignored so a customer sale can be fully
            // settled from advance or posted to credit without a dummy payment.
            if (string.IsNullOrWhiteSpace(tender.AmountText))
            {
                continue;
            }

            if (!Formatters.TryParseMoney(tender.AmountText, out var amount))
            {
                ShowErrorKey("Error.payment_amount_invalid");
                return;
            }

            if (amount == 0)
            {
                continue;
            }

            if (tender.SelectedMethod is null)
            {
                ShowErrorKey("Error.payment_method_invalid");
                return;
            }

            if (amount > grandTotal - submittedTotal)
            {
                ShowErrorKey("Error.payment_exceeds_total");
                return;
            }

            submittedTotal += amount;

            if (!tender.TryGetTendered(out var tendered))
            {
                ShowErrorKey("Validation.AmountInvalid");
                return;
            }

            if (tender.SelectedMethod.IsCashDrawer)
            {
                if (tendered is { } cashTendered && cashTendered < amount)
                {
                    ShowErrorKey("Error.tender_insufficient");
                    return;
                }
            }
            else if (tendered is { } otherTendered && otherTendered != amount)
            {
                ShowErrorKey("Error.non_cash_tender_invalid");
                return;
            }

            if (tender.RequiresReference && string.IsNullOrWhiteSpace(tender.ReferenceText))
            {
                ShowErrorKey("Error.reference_required");
                return;
            }

            payments.Add(new TenderRequest(
                tender.SelectedMethod.Id,
                amount,
                tendered,
                string.IsNullOrWhiteSpace(tender.ReferenceText) ? null : tender.ReferenceText.Trim()));
        }

        if (payments.Count == 0 && SelectedCustomer is null && grandTotal > 0)
        {
            ShowErrorKey("Error.credit_requires_customer");
            return;
        }

        var request = new CreateSaleRequest(
            SelectedCustomer?.Id,
            lines,
            invoiceDiscount,
            payments,
            string.IsNullOrWhiteSpace(SaleNotes) ? null : SaleNotes.Trim(),
            _activeHeldSaleId);

        await RunAsync(async () =>
        {
            var sale = await Api.CreateSaleAsync(request);
            _lastSale = sale;
            ReceiptVisible = true;
            BuildReceiptText();

            CartLines.Clear();
            _activeHeldSaleId = null;
            _autoFillTender = true;
            ResetTenders();
            InvoiceDiscountText = "0";
            SaleNotes = string.Empty;
            _products = await Api.GetProductsAsync();
            _productUnits.Clear();
            foreach (var product in _products.Where(item => item.IsActive)) _productUnits[product.Id] = await Api.GetProductUnitsAsync(product.Id);
            ProjectProducts();
            await ReloadCustomersOnlyAsync();
            await ReloadHeldSalesAsync();
            RecalculateTotals();
            NotifyDataChanged();

            ShowStatusKey("Pos.PostedSuccess", sale.DocumentNumber, Formatters.Money(sale.GrandTotalPaisa));
        });
    }

    protected override void OnLanguageChanged()
    {
        RebuildCustomers();
        ProjectProducts();
        if (_lastSale is not null)
        {
            BuildReceiptText();
        }
    }

    private async Task ReloadCustomersOnlyAsync()
    {
        var bootstrap = await Api.GetBootstrapAsync();
        _bootstrap = bootstrap;
        _storeName = bootstrap.Store.StoreName;
        RebuildCustomers();
    }

    private void RebuildCustomers()
    {
        if (_bootstrap is null)
        {
            return;
        }

        var selectedId = SelectedCustomer?.Id;
        _suppressCustomerSelection = true;
        Customers.Clear();
        Customers.Add(new CustomerOption(null, Loc.Get("WalkInCustomer")));
        foreach (var customer in _bootstrap.Customers.Where(item => item.IsActive))
        {
            Customers.Add(new CustomerOption(customer.Id, customer.Name));
        }

        SelectedCustomer = Customers.FirstOrDefault(item => item.Id == selectedId) ?? Customers[0];
        _suppressCustomerSelection = false;
    }

    private void ProjectProducts()
    {
        var search = ProductSearchText.Trim();
        Products.Clear();
        foreach (var product in _products)
        {
            if (!product.IsActive)
            {
                continue;
            }

            if (!DisplayText.ProductMatches(product, search))
            {
                continue;
            }

            Products.Add(new PosProductRow(product, AddProduct));
        }

        HasNoProducts = Products.Count == 0;
    }

    private void AddProduct(ProductDto product)
        => AddProduct(product, null);

    private void AddProduct(ProductDto product, ProductUnitAdminDto? requestedUnit)
    {
        ClearMessages();
        if (!product.IsActive)
        {
            ShowErrorKey("Error.product_inactive");
            return;
        }

        if (product.StockQuantityMilli <= 0)
        {
            ShowErrorKey("Error.insufficient_stock");
            return;
        }

        var units = _productUnits.GetValueOrDefault(product.Id, []);
        var unit = requestedUnit ?? units.FirstOrDefault(item => item.IsDefaultSaleUnit) ?? units.FirstOrDefault();
        if (unit is null)
        {
            ShowErrorKey("Error.product_unit_missing");
            return;
        }

        var existing = CartLines.FirstOrDefault(item => item.ProductId == product.Id && item.SelectedUnit?.Id == unit.Id);
        if (existing is not null)
        {
            existing.IncrementQuantity();
        }
        else
        {
            CartLines.Add(new CartLineViewModel(product, units, unit, IsMeasuredProduct(product), RecalculateTotals, RemoveCartLine));
        }

        RecalculateTotals();
    }

    [RelayCommand]
    private Task ScanBarcodeAsync() => RunAsync(async () =>
    {
        var barcode = BarcodeText.Trim();
        if (barcode.Length == 0) return;
        var match = await Api.FindProductByBarcodeAsync(barcode);
        if (!_productUnits.ContainsKey(match.Product.Id)) _productUnits[match.Product.Id] = await Api.GetProductUnitsAsync(match.Product.Id);
        AddProduct(match.Product, match.Unit);
        BarcodeText = string.Empty;
    });

    [RelayCommand]
    private Task HoldBillAsync() => RunAsync(async () =>
    {
        if (CartLines.Count == 0)
        {
            ShowErrorKey("Error.empty_cart");
            return;
        }
        if (!Formatters.TryParseMoney(string.IsNullOrWhiteSpace(InvoiceDiscountText) ? "0" : InvoiceDiscountText, out var discount) || discount < 0)
        {
            ShowErrorKey("Error.discount_invalid");
            return;
        }
        if (CartLines.Any(line => line.QuantityMilli <= 0 || line.PriceOverrideInvalid))
        {
            ShowErrorKey(CartLines.Any(line => line.QuantityMilli <= 0) ? "Error.quantity_invalid" : "Validation.PriceInvalid");
            return;
        }
        var lines = CartLines.Select(line => new SaleLineRequest(line.ProductId, line.SelectedUnit?.Id,
            line.QuantityMilli, line.HasUnitPriceOverride ? line.UnitPricePaisa : null, line.LineDiscountPaisa)).ToArray();
        var held = await Api.HoldSaleAsync(new CreateHeldSaleRequest(SelectedCustomer?.Id, lines, discount,
            string.IsNullOrWhiteSpace(SaleNotes) ? null : SaleNotes.Trim()));
        ClearCart();
        await ReloadHeldSalesAsync();
        ShowStatusKey("Pos.HeldSuccess", held.HoldNumber);
    });

    [RelayCommand]
    private Task ResumeHeldBillAsync() => RunAsync(async () =>
    {
        if (SelectedHeldSale is null) return;
        var held = await Api.ResumeHeldSaleAsync(SelectedHeldSale.Id);
        CartLines.Clear();
        _activeHeldSaleId = held.Id;
        foreach (var item in held.Items)
        {
            var product = _products.FirstOrDefault(value => value.Id == item.ProductId);
            if (product is null) continue;
            var units = _productUnits.GetValueOrDefault(product.Id, []);
            var unit = units.FirstOrDefault(value => value.Id == item.ProductUnitId);
            if (unit is null) continue;
            var line = new CartLineViewModel(product, units, unit, IsMeasuredProduct(product), RecalculateTotals, RemoveCartLine)
            {
                QuantityText = Formatters.InputQuantity(item.QuantityMilli),
                LineDiscountText = Formatters.InputMoney(item.LineDiscountPaisa)
            };
            if (item.UnitPricePaisa != unit.SalePricePaisa)
            {
                line.UnitPriceOverrideText = Formatters.InputMoney(item.UnitPricePaisa);
            }
            CartLines.Add(line);
        }
        InvoiceDiscountText = Formatters.InputMoney(held.InvoiceDiscountPaisa);
        SaleNotes = held.Notes ?? string.Empty;
        SelectedCustomer = Customers.FirstOrDefault(item => item.Id == held.CustomerId) ?? Customers.FirstOrDefault();
        RecalculateTotals();
        ShowStatusKey("Pos.ResumedSuccess", held.HoldNumber);
    });

    [RelayCommand]
    private Task VoidHeldBillAsync() => RunAsync(async () =>
    {
        if (SelectedHeldSale is null) return;
        await Api.VoidHeldSaleAsync(SelectedHeldSale.Id);
        ShowStatusKey("Pos.HeldVoided", SelectedHeldSale.Label);
        SelectedHeldSale = null;
        await ReloadHeldSalesAsync();
    });

    private async Task ReloadHeldSalesAsync()
    {
        var held = await Api.GetHeldSalesAsync();
        HeldSales.Clear();
        foreach (var item in held)
        {
            var customer = DisplayText.Customer(item.CustomerName);
            HeldSales.Add(new HeldSaleOption(item.Id,
                $"{item.HoldNumber} · {customer} · {Formatters.Money(item.GrandTotalPaisa)}"));
        }
        if (SelectedHeldSale is not null) SelectedHeldSale = HeldSales.FirstOrDefault(item => item.Id == SelectedHeldSale.Id);
    }

    private void RemoveCartLine(CartLineViewModel line)
    {
        CartLines.Remove(line);
        RecalculateTotals();
    }

    private bool IsMeasuredProduct(ProductDto product) => _bootstrap?.Units
        .FirstOrDefault(item => item.Id == product.BaseUnitId)?.Dimension is "Mass" or "Volume";

    private PaymentMethodDto? SelectedDefaultMethod() =>
        PaymentMethods.FirstOrDefault(item => item.IsCashDrawer) ?? PaymentMethods.FirstOrDefault();

    private TenderViewModel CreateTender(PaymentMethodDto? method)
    {
        var tender = new TenderViewModel(PaymentMethods, method, OnTenderChanged, RemoveTender);
        if (_autoFillTender)
        {
            tender.SetAmountSilently(0);
        }

        return tender;
    }

    private void ResetTenders()
    {
        _updatingTenders = true;
        Tenders.Clear();
        var tender = CreateTender(SelectedDefaultMethod());
        Tenders.Add(tender);
        _updatingTenders = false;
        UpdateTenderRemovalState();
        HasTenders = Tenders.Count > 0;
    }

    private void OnTenderChanged(TenderViewModel tender, bool amountEdited)
    {
        if (_updatingTenders)
        {
            return;
        }

        if (amountEdited)
        {
            _autoFillTender = false;
        }

        RecalculateTotals();
    }

    private void RemoveTender(TenderViewModel tender)
    {
        if (Tenders.Count <= 1)
        {
            return;
        }

        Tenders.Remove(tender);
        _autoFillTender = false;
        UpdateTenderRemovalState();
        RecalculateTotals();
    }

    private void UpdateTenderRemovalState()
    {
        var canRemove = Tenders.Count > 1;
        foreach (var tender in Tenders)
        {
            tender.CanRemove = canRemove;
        }

        HasTenders = Tenders.Count > 0;
    }

    private void RecalculateTotals()
    {
        long subtotal = 0;
        long lineDiscounts = 0;
        long tax = 0;
        foreach (var line in CartLines)
        {
            subtotal += line.GrossPaisa;
            lineDiscounts += line.LineDiscountPaisa;
            tax += line.TaxPaisa;
        }

        long invoiceDiscount = 0;
        if (!string.IsNullOrWhiteSpace(InvoiceDiscountText))
        {
            Formatters.TryParseMoney(InvoiceDiscountText, out invoiceDiscount);
        }

        subtotal = Math.Max(0, subtotal);
        lineDiscounts = Math.Max(0, lineDiscounts);
        if (invoiceDiscount < 0)
        {
            invoiceDiscount = 0;
        }

        var grandTotal = subtotal - lineDiscounts - invoiceDiscount + tax;
        if (grandTotal < 0)
        {
            grandTotal = 0;
        }

        if (_autoFillTender && Tenders.Count == 1)
        {
            Tenders[0].SetAmountSilently(grandTotal);
        }

        long paid = 0;
        long change = 0;
        foreach (var tender in Tenders)
        {
            paid += tender.AmountPaisa;
            if (tender.IsCashDrawer && !string.IsNullOrWhiteSpace(tender.TenderedText) && Formatters.TryParseMoney(tender.TenderedText, out var tendered))
            {
                var over = tendered - tender.AmountPaisa;
                if (over > 0)
                {
                    change += over;
                }
            }
        }

        long due = Math.Max(0, grandTotal - paid);
        long advanceAvailable = 0;
        if (SelectedCustomer?.Id is { } customerId && _bootstrap is not null)
        {
            var customer = _bootstrap.Customers.FirstOrDefault(item => item.Id == customerId);
            if (customer is not null && customer.BalancePaisa < 0)
            {
                advanceAvailable = -customer.BalancePaisa;
            }
        }

        var advanceApplied = Math.Min(due, advanceAvailable);
        var credit = due - advanceApplied;

        SubtotalText = Formatters.Money(subtotal);
        DiscountText = Formatters.Money(lineDiscounts + invoiceDiscount);
        TaxText = Formatters.Money(tax);
        GrandTotalText = Formatters.Money(grandTotal);
        PaidText = Formatters.Money(paid);
        AdvanceAvailableText = Formatters.Money(advanceAvailable);
        AdvanceAppliedText = Formatters.Money(advanceApplied);
        CreditText = Formatters.Money(credit);
        ChangeText = Formatters.Money(change);
        HasCartLines = CartLines.Count > 0;
    }

    private void BuildReceiptText()
    {
        var sale = _lastSale;
        if (sale is null)
        {
            ReceiptText = string.Empty;
            return;
        }

        var builder = new StringBuilder();
        builder.AppendLine(_storeName);
        builder.AppendLine(sale.DocumentNumber + "  " + Formatters.DateTime(sale.SaleDateUtc));
        builder.AppendLine(DisplayText.Customer(sale.CustomerName));
        builder.AppendLine(new string('-', 34));
        foreach (var item in sale.Items)
        {
            builder.AppendLine(
                $"{item.ProductName}  {Formatters.QuantityWithUnit(item.QuantityMilli, item.UnitName)} x {Formatters.Money(item.UnitPricePaisa)} = {Formatters.Money(item.LineTotalPaisa)}");
        }

        builder.AppendLine(new string('-', 34));
        builder.AppendLine($"{Loc.Get("Receipt.Subtotal")}: {Formatters.Money(sale.SubtotalPaisa)}");
        builder.AppendLine($"{Loc.Get("Receipt.Discount")}: {Formatters.Money(sale.LineDiscountTotalPaisa + sale.InvoiceDiscountPaisa)}");
        builder.AppendLine($"{Loc.Get("Receipt.Tax")}: {Formatters.Money(sale.TaxTotalPaisa)}");
        builder.AppendLine($"{Loc.Get("Receipt.Total")}: {Formatters.Money(sale.GrandTotalPaisa)}");
        builder.AppendLine($"{Loc.Get("Receipt.Paid")}: {Formatters.Money(sale.PaidTotalPaisa)}");
        builder.AppendLine($"{Loc.Get("Receipt.AdvanceApplied")}: {Formatters.Money(sale.AdvanceAppliedPaisa)}");
        builder.AppendLine($"{Loc.Get("Receipt.Change")}: {Formatters.Money(sale.ChangePaisa)}");
        builder.AppendLine($"{Loc.Get("Receipt.Credit")}: {Formatters.Money(sale.CreditPaisa)}");
        foreach (var payment in sale.Payments)
        {
            builder.AppendLine($"{payment.MethodName}: {Formatters.Money(payment.AmountPaisa)}");
        }

        ReceiptText = builder.ToString();
    }
}
