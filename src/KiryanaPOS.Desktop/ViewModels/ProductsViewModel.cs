using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record CategoryChoice(Guid? Id, string Name);
public sealed record PriceTypeChoice(string Code, string Label);
public sealed record ProductPriceRow(Guid Id, string Summary);
public sealed record ProductImageRow(Guid Id, string Summary, bool IsPrimary);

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
    private IReadOnlyList<ProductTranslationDto> _editingTranslations = [];
    private bool _suppressSelection;

    public ProductsViewModel(ApiClient api)
        : base(api)
    {
        RebuildPriceTypes(null);
    }

    public override string PageTitleKey => "Products.Title";

    public ObservableCollection<ProductRow> Products { get; } = [];

    public ObservableCollection<UnitDto> Units { get; } = [];

    public ObservableCollection<CategoryChoice> Categories { get; } = [];

    public ObservableCollection<CategoryChoice> Brands { get; } = [];

    public ObservableCollection<ProductUnitAdminDto> ProductUnits { get; } = [];
    public ObservableCollection<ProductBarcodeDto> ProductBarcodes { get; } = [];
    public ObservableCollection<ProductPriceRow> ProductPrices { get; } = [];
    public ObservableCollection<PriceTypeChoice> PriceTypes { get; } = [];
    public ObservableCollection<ProductImageRow> ProductImages { get; } = [];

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
    private string _editorNameUr = string.Empty;

    [ObservableProperty]
    private string _editorNameSd = string.Empty;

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
        _ = LoadProductPricesAsync();
        _ = LoadProductImagesAsync();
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

    [ObservableProperty]
    private PriceTypeChoice? _selectedPriceType;

    [ObservableProperty]
    private string _editorPriceAmount = "0";

    [ObservableProperty]
    private ProductImageRow? _selectedProductImage;

    [ObservableProperty]
    private Bitmap? _selectedImagePreview;

    [ObservableProperty]
    private bool _hasSelectedImagePreview;

    [ObservableProperty]
    private string _editorImagePath = string.Empty;

    [ObservableProperty]
    private string _editorImageAltText = string.Empty;

    [ObservableProperty]
    private bool _editorImagePrimary;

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
        _editingTranslations = [];
        EditorTitle = Loc.Get("Products.NewTitle");
        EditorSku = string.Empty;
        EditorName = string.Empty;
        EditorNameUr = string.Empty;
        EditorNameSd = string.Empty;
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
        ProductPrices.Clear();
        ClearProductImages();
        EditorPriceAmount = "0";
        EditorImagePath = string.Empty;
        EditorImageAltText = string.Empty;
        EditorImagePrimary = false;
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
        RebuildPriceTypes(SelectedPriceType?.Code);
        _ = LoadProductPricesAsync();
        ProjectRows();
    }

    private void RebuildPriceTypes(string? selectedCode)
    {
        PriceTypes.Clear();
        PriceTypes.Add(new PriceTypeChoice("Retail", DisplayText.PriceType("Retail")));
        PriceTypes.Add(new PriceTypeChoice("Wholesale", DisplayText.PriceType("Wholesale")));
        PriceTypes.Add(new PriceTypeChoice("MinimumSale", DisplayText.PriceType("MinimumSale")));
        PriceTypes.Add(new PriceTypeChoice("PurchaseReference", DisplayText.PriceType("PurchaseReference")));
        SelectedPriceType = PriceTypes.FirstOrDefault(item => item.Code == selectedCode) ?? PriceTypes.FirstOrDefault();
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
            query = query.Where(item => DisplayText.ProductMatches(item, search));
        }

        _suppressSelection = true;
        SelectedProduct = null;
        Products.Clear();
        foreach (var item in query)
        {
            Products.Add(new ProductRow(
                item.Id,
                item.Sku,
                DisplayText.ProductName(item),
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
        _editingTranslations = product.Translations ?? [];
        IsNewProduct = false;
        EditorTitle = Loc.Get("Products.EditTitle");
        EditorSku = product.Sku;
        EditorName = product.Name;
        EditorNameUr = _editingTranslations.FirstOrDefault(item =>
            string.Equals(item.LanguageCode, "ur", StringComparison.OrdinalIgnoreCase))?.Name ?? string.Empty;
        EditorNameSd = _editingTranslations.FirstOrDefault(item =>
            string.Equals(item.LanguageCode, "sd", StringComparison.OrdinalIgnoreCase))?.Name ?? string.Empty;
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
        ProductPrices.Clear();
        ClearProductImages();
        EditorPriceAmount = "0";
        EditorImagePath = string.Empty;
        EditorImageAltText = string.Empty;
        EditorImagePrimary = false;
        _ = LoadProductUnitsAsync(product);
        _ = LoadProductImagesAsync();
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
            await LoadProductPricesAsync();
            await LoadProductImagesAsync();
            ShowStatusKey("Products.Saved", EditorSku, EditorName);
        });
    }

    [RelayCommand]
    private async Task SavePriceAsync()
    {
        if (_editingId is not { } productId || SelectedPackagingUnit is null || SelectedPriceType is null)
        {
            return;
        }

        if (!Formatters.TryParseMoney(EditorPriceAmount, out var amount) || amount < 0)
        {
            ShowErrorKey("Validation.PriceInvalid");
            return;
        }

        await RunAsync(async () =>
        {
            var productUnit = ProductUnits.FirstOrDefault(item => item.UnitId == SelectedPackagingUnit.Id);
            if (productUnit is null)
            {
                ShowErrorKey("Products.SaveUnitFirst");
                return;
            }

            await Api.SaveProductPriceAsync(productId, new SaveProductPriceRequest(productUnit.Id, SelectedPriceType.Code, amount));
            if (SelectedPriceType.Code == "Retail" && SelectedUnit is not null && productUnit.UnitId == SelectedUnit.Id)
            {
                EditorSalePrice = Formatters.InputMoney(amount);
            }

            await LoadProductPricesAsync();
            await ReloadProductsAsync();
            ShowStatusKey("Products.PriceSaved", SelectedPriceType.Label, Formatters.Money(amount));
        });
    }

    private async Task LoadProductPricesAsync()
    {
        if (_editingId is not { } productId)
        {
            ProductPrices.Clear();
            return;
        }

        try
        {
            var prices = await Api.GetProductPricesAsync(productId);
            ProductPrices.Clear();
            foreach (var price in prices)
            {
                var unit = string.IsNullOrWhiteSpace(price.UnitSymbol)
                    ? price.UnitName
                    : $"{price.UnitName} ({price.UnitSymbol})";
                var from = price.EffectiveFromUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                var to = price.EffectiveToUtc is { } until
                    ? until.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                    : Loc.Get("Products.CurrentPrice");
                ProductPrices.Add(new ProductPriceRow(
                    price.Id,
                    $"{DisplayText.PriceType(price.PriceType)} / {unit}: {Formatters.Money(price.AmountPaisa)} ({from} - {to})"));
            }
        }
        catch (Exception exception)
        {
            ShowError(exception);
        }
    }

    partial void OnSelectedProductImageChanged(ProductImageRow? value)
    {
        _ = LoadSelectedImagePreviewAsync(value);
    }

    [RelayCommand]
    private Task AddImageAsync() => RunAsync(async () =>
    {
        if (_editingId is not { } productId) return;
        var path = EditorImagePath.Trim().Trim('"');
        if (path.Length == 0 || !File.Exists(path))
        {
            ShowErrorKey("Validation.ImagePathRequired");
            return;
        }

        var contentType = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => string.Empty
        };
        if (contentType.Length == 0)
        {
            ShowErrorKey("Validation.ImageTypeInvalid");
            return;
        }

        var info = new FileInfo(path);
        if (info.Length is < 1 or > 2 * 1024 * 1024)
        {
            ShowErrorKey("Validation.ImageTooLarge");
            return;
        }

        var content = await File.ReadAllBytesAsync(path);
        var saved = await Api.SaveProductImageAsync(productId, new SaveProductImageRequest(
            info.Name,
            contentType,
            Convert.ToBase64String(content),
            string.IsNullOrWhiteSpace(EditorImageAltText) ? null : EditorImageAltText.Trim(),
            EditorImagePrimary));
        EditorImagePath = string.Empty;
        EditorImageAltText = string.Empty;
        EditorImagePrimary = false;
        await LoadProductImagesAsync();
        SelectedProductImage = ProductImages.FirstOrDefault(item => item.Id == saved.Id);
        ShowStatusKey("Products.ImageSaved", info.Name);
    });

    [RelayCommand]
    private Task SetPrimaryImageAsync() => RunAsync(async () =>
    {
        if (_editingId is not { } productId || SelectedProductImage is null) return;
        await Api.SetPrimaryProductImageAsync(productId, SelectedProductImage.Id);
        var selectedId = SelectedProductImage.Id;
        await LoadProductImagesAsync();
        SelectedProductImage = ProductImages.FirstOrDefault(item => item.Id == selectedId);
        ShowStatusKey("Products.ImagePrimarySaved");
    });

    [RelayCommand]
    private Task DeleteImageAsync() => RunAsync(async () =>
    {
        if (_editingId is not { } productId || SelectedProductImage is null) return;
        await Api.DeleteProductImageAsync(productId, SelectedProductImage.Id);
        await LoadProductImagesAsync();
        ShowStatusKey("Products.ImageDeleted");
    });

    private async Task LoadProductImagesAsync()
    {
        if (_editingId is not { } productId)
        {
            ClearProductImages();
            return;
        }

        try
        {
            var selectedId = SelectedProductImage?.Id;
            var images = await Api.GetProductImagesAsync(productId);
            ProductImages.Clear();
            foreach (var image in images)
            {
                var label = string.IsNullOrWhiteSpace(image.AltText) ? Loc.Get("Products.Image") : image.AltText;
                var summary = $"{label} · {image.ContentType} · {image.ByteSize:N0} B";
                if (image.IsPrimary)
                {
                    summary += $" · {Loc.Get("Products.PrimaryImage")}";
                }

                ProductImages.Add(new ProductImageRow(image.Id, summary, image.IsPrimary));
            }

            SelectedProductImage = ProductImages.FirstOrDefault(item => item.Id == selectedId)
                ?? ProductImages.FirstOrDefault();
        }
        catch (Exception exception)
        {
            ShowError(exception);
        }
    }

    private async Task LoadSelectedImagePreviewAsync(ProductImageRow? row)
    {
        if (_editingId is not { } productId || row is null)
        {
            SelectedImagePreview = null;
            HasSelectedImagePreview = false;
            return;
        }

        try
        {
            var bytes = await Api.GetProductImageContentAsync(productId, row.Id);
            using var stream = new MemoryStream(bytes);
            SelectedImagePreview = new Bitmap(stream);
            HasSelectedImagePreview = true;
        }
        catch (Exception)
        {
            SelectedImagePreview = null;
            HasSelectedImagePreview = false;
        }
    }

    private void ClearProductImages()
    {
        ProductImages.Clear();
        SelectedProductImage = null;
        SelectedImagePreview = null;
        HasSelectedImagePreview = false;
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
        _editingTranslations = [];
        ProductPrices.Clear();
        ClearProductImages();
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

        var translations = new List<SaveProductTranslationRequest>
        {
            BuildTranslationRequest("ur", EditorNameUr),
            BuildTranslationRequest("sd", EditorNameSd)
        };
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
            expiryDate,
            translations);
        return true;
    }

    private SaveProductTranslationRequest BuildTranslationRequest(string languageCode, string enteredName)
    {
        var name = enteredName?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            return new SaveProductTranslationRequest(languageCode, string.Empty);
        }

        var existing = _editingTranslations.FirstOrDefault(item =>
            string.Equals(item.LanguageCode, languageCode, StringComparison.OrdinalIgnoreCase));
        return new SaveProductTranslationRequest(
            languageCode,
            name,
            existing?.ShortName,
            existing?.Description,
            existing?.Keywords,
            true);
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
