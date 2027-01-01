using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record CategoryChoice(Guid? Id, string Name);

public sealed record ProductRow(
    Guid Id,
    string Sku,
    string Name,
    string CategoryName,
    string UnitName,
    string SalePriceText,
    string AverageCostText,
    string StockText,
    string ValueText,
    string TaxRateText,
    bool IsLowStock);

public partial class ProductsViewModel : PageViewModel
{
    private IReadOnlyList<ProductDto> _products = [];
    private BootstrapDto? _bootstrap;
    private Guid? _editingId;
    private bool _suppressSelection;

    public ProductsViewModel(ApiClient api)
        : base(api)
    {
    }

    public override string PageTitleKey => "Products.Title";

    public ObservableCollection<ProductRow> Products { get; } = [];

    public ObservableCollection<UnitDto> Units { get; } = [];

    public ObservableCollection<CategoryChoice> Categories { get; } = [];

    public ObservableCollection<CategoryChoice> Brands { get; } = [];

    public ObservableCollection<ProductUnitAdminDto> ProductUnits { get; } = [];
    public ObservableCollection<ProductBarcodeDto> ProductBarcodes { get; } = [];

    [ObservableProperty]
    private string _searchText = string.Empty;

    partial void OnSearchTextChanged(string value) => ProjectRows();

    [ObservableProperty]
    private ProductRow? _selectedProduct;

    partial void OnSelectedProductChanged(ProductRow? value)
    {
        if (_suppressSelection || value is null)
        {
            return;
        }

        var product = _products.FirstOrDefault(item => item.Id == value.Id);
        if (product is not null)
        {
            OpenEditor(product);
        }
    }

    [ObservableProperty]
    private bool _hasNoProducts = true;

    [ObservableProperty]
    private bool _isEditorOpen;

    [ObservableProperty]
    private bool _isNewProduct = true;

    [ObservableProperty]
    private string _editorTitle = string.Empty;

    [ObservableProperty]
    private string _editorSku = string.Empty;

    [ObservableProperty]
    private string _editorName = string.Empty;

    [ObservableProperty]
    private CategoryChoice? _selectedCategory;

    [ObservableProperty]
    private CategoryChoice? _selectedBrand;

    [ObservableProperty]
    private UnitDto? _selectedUnit;

    [ObservableProperty]
    private UnitDto? _selectedPackagingUnit;

    partial void OnSelectedPackagingUnitChanged(UnitDto? value)
    {
        if (value is null) return;
        var existing = ProductUnits.FirstOrDefault(item => item.UnitId == value.Id);
        EditorConversionNumerator = (existing?.ConversionNumerator ?? 1).ToString(CultureInfo.InvariantCulture);
        EditorConversionDenominator = (existing?.ConversionDenominator ?? 1).ToString(CultureInfo.InvariantCulture);
        EditorBarcode = existing?.Barcode ?? string.Empty;
        EditorDefaultSaleUnit = existing?.IsDefaultSaleUnit ?? false;
        EditorDefaultPurchaseUnit = existing?.IsDefaultPurchaseUnit ?? false;
        EditorPackagingSalePrice = Formatters.InputMoney(existing?.SalePricePaisa ?? 0);
        _ = ReloadBarcodesAsync();
    }

    [ObservableProperty]
    private string _editorConversionNumerator = "1";

    [ObservableProperty]
    private string _editorConversionDenominator = "1";

    [ObservableProperty]
    private string _editorBarcode = string.Empty;

    [ObservableProperty]
    private string _newBarcode = string.Empty;

    [ObservableProperty]
    private bool _editorDefaultSaleUnit = true;

    [ObservableProperty]
    private bool _editorDefaultPurchaseUnit = true;

    [ObservableProperty]
    private string _editorSalePrice = "0";

    [ObservableProperty]
    private string _editorPackagingSalePrice = "0";

    [ObservableProperty]
    private string _editorTaxRate = "0";

    [ObservableProperty]
    private string _editorReorderLevel = "0";

    [ObservableProperty]
    private string _editorOpeningQuantity = string.Empty;

    [ObservableProperty]
    private string _editorOpeningCost = string.Empty;

    [ObservableProperty]
    private bool _editorIsActive = true;

    [ObservableProperty]
    private bool _editorIsBatchTracked;

    [ObservableProperty]
    private bool _editorIsExpiryTracked;

    [ObservableProperty]
    private string _editorOpeningBatchNumber = string.Empty;

    [ObservableProperty]
    private string _editorOpeningManufacturingDate = string.Empty;

    [ObservableProperty]
    private string _editorOpeningExpiryDate = string.Empty;

    public override Task LoadAsync() => RunAsync(async () =>
    {
        await ReloadMasterDataAsync();
        await ReloadProductsAsync();
        CloseEditor();
    });

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private void NewProduct()
    {
        ClearMessages();
        _editingId = null;
        _suppressSelection = true;
        SelectedProduct = null;
        _suppressSelection = false;

        IsNewProduct = true;
        EditorTitle = Loc.Get("Products.NewTitle");
        EditorSku = string.Empty;
        EditorName = string.Empty;
        SelectedCategory = Categories.FirstOrDefault();
        SelectedBrand = Brands.FirstOrDefault();
        SelectedUnit = Units.FirstOrDefault();
        EditorSalePrice = "0";
        EditorTaxRate = "0";
        EditorReorderLevel = "0";
        EditorOpeningQuantity = string.Empty;
        EditorOpeningCost = string.Empty;
        EditorOpeningBatchNumber = string.Empty;
        EditorOpeningManufacturingDate = string.Empty;
        EditorOpeningExpiryDate = string.Empty;
        EditorIsBatchTracked = false;
        EditorIsExpiryTracked = false;
        EditorBarcode = string.Empty;
        SelectedPackagingUnit = SelectedUnit;
        EditorConversionNumerator = "1";
        EditorConversionDenominator = "1";
        EditorDefaultSaleUnit = true;
        EditorDefaultPurchaseUnit = true;
        ProductUnits.Clear();
        ProductBarcodes.Clear();
        EditorIsActive = true;
        IsEditorOpen = true;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        CloseEditor();
        ClearMessages();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (!TryBuildRequest(out var request, out var errorKey))
        {
            ShowErrorKey(errorKey);
            return;
        }

        await RunAsync(async () =>
        {
            var result = await Api.SaveProductAsync(request);
            await ReloadProductsAsync();
            CloseEditor();
            ShowStatusKey("Products.Saved", result.Sku, result.Name);
        });
    }

    protected override void OnLanguageChanged()
    {
        OnPropertyChanged(nameof(EditorTitle));
        var selectedCategoryId = SelectedCategory?.Id;
        var selectedUnitId = SelectedUnit?.Id;
        RebuildLookupsPreservingSelection(selectedCategoryId, selectedUnitId, SelectedBrand?.Id);
        ProjectRows();
    }

    private async Task ReloadMasterDataAsync()
    {
        _bootstrap = await Api.GetBootstrapAsync();
        RebuildLookupsPreservingSelection(SelectedCategory?.Id, SelectedUnit?.Id, SelectedBrand?.Id);
    }

    private void RebuildLookupsPreservingSelection(Guid? categoryId, Guid? unitId, Guid? brandId)
    {
        Categories.Clear();
        Categories.Add(new CategoryChoice(null, Loc.Get("Products.Uncategorized")));
        if (_bootstrap is not null)
        {
            foreach (var category in _bootstrap.Categories)
            {
                Categories.Add(new CategoryChoice(category.Id, category.Name));
            }
        }

        SelectedCategory = Categories.FirstOrDefault(item => item.Id == categoryId) ?? Categories.FirstOrDefault();

        Brands.Clear();
        Brands.Add(new CategoryChoice(null, Loc.Get("Products.NoBrand")));
        if (_bootstrap?.Brands is not null)
            foreach (var brand in _bootstrap.Brands) Brands.Add(new CategoryChoice(brand.Id, brand.Name));
        SelectedBrand = Brands.FirstOrDefault(item => item.Id == brandId) ?? Brands.FirstOrDefault();

        Units.Clear();
        if (_bootstrap is not null)
        {
            foreach (var unit in _bootstrap.Units)
            {
                Units.Add(unit);
            }
        }

        SelectedUnit = Units.FirstOrDefault(item => item.Id == unitId) ?? Units.FirstOrDefault();
    }

    private async Task ReloadProductsAsync()
    {
        _products = await Api.GetProductsAsync();
        ProjectRows();
    }

    private void ProjectRows()
    {
        var query = _products.AsEnumerable();
        var search = SearchText.Trim();
        if (search.Length > 0)
        {
            query = query.Where(item =>
                item.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || item.Sku.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        _suppressSelection = true;
        SelectedProduct = null;
        Products.Clear();
        foreach (var item in query)
        {
            Products.Add(new ProductRow(
                item.Id,
                item.Sku,
                item.Name,
                item.CategoryName ?? Loc.Get("Products.Uncategorized"),
                string.IsNullOrWhiteSpace(item.UnitSymbol) ? item.UnitName : $"{item.UnitName} ({item.UnitSymbol})",
                Formatters.Money(item.SalePricePaisa),
                Formatters.Money(item.AverageCostPaisa),
                Formatters.QuantityWithUnit(item.StockQuantityMilli, item.BaseUnitSymbol),
                Formatters.Money(item.StockValuePaisa),
                Formatters.Rate(item.TaxRateBasisPoints),
                item.IsLowStock));
        }

        _suppressSelection = false;
        HasNoProducts = Products.Count == 0;
    }

    private void OpenEditor(ProductDto product)
    {
        _editingId = product.Id;
        IsNewProduct = false;
        EditorTitle = Loc.Get("Products.EditTitle");
        EditorSku = product.Sku;
        EditorName = product.Name;
        SelectedCategory = Categories.FirstOrDefault(item => item.Id == product.CategoryId) ?? Categories.FirstOrDefault();
        SelectedBrand = Brands.FirstOrDefault(item => item.Id == product.BrandId) ?? Brands.FirstOrDefault();
        SelectedUnit = Units.FirstOrDefault(item => item.Id == product.BaseUnitId) ?? Units.FirstOrDefault();
        EditorSalePrice = Formatters.InputMoney(product.SalePricePaisa);
        EditorTaxRate = Formatters.InputRate(product.TaxRateBasisPoints);
        EditorReorderLevel = Formatters.InputQuantity(product.ReorderLevelMilli);
        EditorOpeningQuantity = string.Empty;
        EditorOpeningCost = string.Empty;
        EditorOpeningBatchNumber = string.Empty;
        EditorOpeningManufacturingDate = string.Empty;
        EditorOpeningExpiryDate = string.Empty;
        EditorIsBatchTracked = product.IsBatchTracked;
        EditorIsExpiryTracked = product.IsExpiryTracked;
        EditorIsActive = product.IsActive;
        _ = LoadProductUnitsAsync(product);
        IsEditorOpen = true;
    }

    private async Task LoadProductUnitsAsync(ProductDto product)
    {
        try
        {
            var units = await Api.GetProductUnitsAsync(product.Id);
            ProductUnits.Clear();
            foreach (var item in units) ProductUnits.Add(item);
            var defaultUnit = units.FirstOrDefault(item => item.Id == product.DefaultProductUnitId) ?? units.FirstOrDefault();
            if (defaultUnit is not null)
            {
                SelectedPackagingUnit = Units.FirstOrDefault(item => item.Id == defaultUnit.UnitId);
                EditorConversionNumerator = defaultUnit.ConversionNumerator.ToString(CultureInfo.InvariantCulture);
                EditorConversionDenominator = defaultUnit.ConversionDenominator.ToString(CultureInfo.InvariantCulture);
                EditorSalePrice = Formatters.InputMoney(defaultUnit.SalePricePaisa);
                EditorBarcode = defaultUnit.Barcode ?? string.Empty;
                var baseUnit = units.FirstOrDefault(item => item.UnitId == product.BaseUnitId);
                if (baseUnit is not null) EditorSalePrice = Formatters.InputMoney(baseUnit.SalePricePaisa);
                EditorDefaultSaleUnit = defaultUnit.IsDefaultSaleUnit;
                EditorDefaultPurchaseUnit = defaultUnit.IsDefaultPurchaseUnit;
            }
        }
        catch (Exception exception) { ShowError(exception); }
    }

    [RelayCommand]
    private async Task SaveProductUnitAsync()
    {
        if (_editingId is not { } productId || SelectedPackagingUnit is null) return;
        if (!long.TryParse(EditorConversionNumerator, NumberStyles.None, CultureInfo.InvariantCulture, out var numerator)
            || !long.TryParse(EditorConversionDenominator, NumberStyles.None, CultureInfo.InvariantCulture, out var denominator)
            || numerator <= 0 || denominator <= 0 || !Formatters.TryParseMoney(EditorPackagingSalePrice, out var price))
        {
            ShowErrorKey("Validation.QuantityInvalid");
            return;
        }
        await RunAsync(async () =>
        {
            var existing = ProductUnits.FirstOrDefault(item => item.UnitId == SelectedPackagingUnit.Id);
            await Api.SaveProductUnitAsync(productId, new SaveProductUnitRequest(existing?.Id, SelectedPackagingUnit.Id,
                numerator, denominator, EditorDefaultSaleUnit, EditorDefaultPurchaseUnit, price,
                string.IsNullOrWhiteSpace(EditorBarcode) ? null : EditorBarcode.Trim(), "Internal"));
            var product = _products.FirstOrDefault(item => item.Id == productId);
            if (product is not null) await LoadProductUnitsAsync(product);
            await ReloadBarcodesAsync();
            ShowStatusKey("Products.Saved", EditorSku, EditorName);
        });
    }

    [RelayCommand]
    private Task AddBarcodeAsync() => RunAsync(async () =>
    {
        if (_editingId is not { } productId || SelectedPackagingUnit is null || string.IsNullOrWhiteSpace(NewBarcode)) return;
        var productUnit = ProductUnits.FirstOrDefault(item => item.UnitId == SelectedPackagingUnit.Id);
        if (productUnit is null)
        {
            ShowErrorKey("Products.SaveUnitFirst");
            return;
        }
        var isPrimary = ProductBarcodes.All(item => !item.IsActive || !item.IsPrimary);
        await Api.SaveProductBarcodeAsync(productId, new SaveProductBarcodeRequest(null, productUnit.Id, NewBarcode.Trim(), "Internal", isPrimary));
        NewBarcode = string.Empty;
        await ReloadBarcodesAsync();
        ShowStatusKey("Products.Saved", EditorSku, EditorName);
    });

    private async Task ReloadBarcodesAsync()
    {
        ProductBarcodes.Clear();
        if (_editingId is not { } productId || SelectedPackagingUnit is null) return;
        var productUnit = ProductUnits.FirstOrDefault(item => item.UnitId == SelectedPackagingUnit.Id);
        if (productUnit is null) return;
        foreach (var barcode in await Api.GetProductBarcodesAsync(productId, productUnit.Id)) ProductBarcodes.Add(barcode);
    }

    private void CloseEditor()
    {
        IsEditorOpen = false;
        _editingId = null;
        _suppressSelection = true;
        SelectedProduct = null;
        _suppressSelection = false;
    }

    private bool TryBuildRequest(out SaveProductRequest request, out string errorKey)
    {
        request = null!;
        errorKey = string.Empty;
        if (string.IsNullOrWhiteSpace(EditorSku))
        {
            errorKey = "Validation.SkuRequired";
            return false;
        }

        if (string.IsNullOrWhiteSpace(EditorName))
        {
            errorKey = "Validation.NameRequired";
            return false;
        }

        if (SelectedUnit is null)
        {
            errorKey = "Validation.UnitRequired";
            return false;
        }

        if (!Formatters.TryParseMoney(EditorSalePrice, out var salePrice))
        {
            errorKey = "Validation.PriceInvalid";
            return false;
        }

        var taxText = string.IsNullOrWhiteSpace(EditorTaxRate) ? "0" : EditorTaxRate;
        if (!Formatters.TryParseRate(taxText, out var taxRate))
        {
            errorKey = "Validation.TaxInvalid";
            return false;
        }

        var reorderText = string.IsNullOrWhiteSpace(EditorReorderLevel) ? "0" : EditorReorderLevel;
        if (!Formatters.TryParseQuantity(reorderText, out var reorderLevel))
        {
            errorKey = "Validation.QuantityInvalid";
            return false;
        }

        long openingQuantity = 0;
        long openingCost = 0;
        if (IsNewProduct)
        {
            if (!string.IsNullOrWhiteSpace(EditorOpeningQuantity) && !Formatters.TryParseQuantity(EditorOpeningQuantity, out openingQuantity))
            {
                errorKey = "Validation.QuantityInvalid";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(EditorOpeningCost) && !Formatters.TryParseMoney(EditorOpeningCost, out openingCost))
            {
                errorKey = "Validation.PriceInvalid";
                return false;
            }

            if (openingQuantity == 0 && openingCost > 0)
            {
                errorKey = "Validation.OpeningQuantityRequired";
                return false;
            }
        }

        if (EditorIsExpiryTracked && !EditorIsBatchTracked)
        {
            errorKey = "Validation.ExpiryRequiresBatch";
            return false;
        }

        if (!TryParseOptionalDate(EditorOpeningManufacturingDate, out var manufacturingDate))
        {
            errorKey = "Validation.DateInvalid";
            return false;
        }

        if (!TryParseOptionalDate(EditorOpeningExpiryDate, out var expiryDate))
        {
            errorKey = "Validation.DateInvalid";
            return false;
        }

        if (IsNewProduct && openingQuantity > 0)
        {
            if (EditorIsBatchTracked && string.IsNullOrWhiteSpace(EditorOpeningBatchNumber))
            {
                errorKey = "Validation.BatchNumberRequired";
                return false;
            }

            if (EditorIsExpiryTracked && expiryDate is null)
            {
                errorKey = "Validation.ExpiryDateRequired";
                return false;
            }
        }

        request = new SaveProductRequest(
            IsNewProduct ? null : _editingId,
            EditorSku.Trim(),
            EditorName.Trim(),
            SelectedCategory?.Id,
            SelectedUnit.Id,
            salePrice,
            taxRate,
            reorderLevel,
            EditorIsActive,
            openingQuantity,
            openingCost,
            SelectedBrand?.Id,
            string.IsNullOrWhiteSpace(EditorBarcode) ? null : EditorBarcode.Trim(),
            EditorIsBatchTracked,
            EditorIsExpiryTracked,
            string.IsNullOrWhiteSpace(EditorOpeningBatchNumber) ? null : EditorOpeningBatchNumber.Trim(),
            manufacturingDate,
            expiryDate);
        return true;
    }

    private static bool TryParseOptionalDate(string value, out DateOnly? date)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            date = null;
            return true;
        }

        if (DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            date = parsed;
            return true;
        }

        date = null;
        return false;
    }
}
