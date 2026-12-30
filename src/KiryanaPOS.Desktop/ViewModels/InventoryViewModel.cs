using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record InventoryAdjustmentTypeOption(string Code, string Label);
public sealed record StockMovementRow(string ProductName, string MovementType, string QuantityText, string BalanceText, string CostText, string DocumentNumber);

public sealed partial class StockCountDraftRow : ObservableObject
{
    public StockCountDraftRow(ProductDto product)
    {
        ProductId = product.Id;
        ProductName = product.Name;
        SystemQuantityText = Formatters.QuantityWithUnit(product.StockQuantityMilli, product.BaseUnitSymbol ?? product.UnitSymbol);
    }
    public Guid ProductId { get; }
    public string ProductName { get; }
    public string SystemQuantityText { get; }
    [ObservableProperty] private string _countedQuantityText = string.Empty;
}

public partial class InventoryViewModel : PageViewModel
{
    public InventoryViewModel(ApiClient api) : base(api) { }
    public override string PageTitleKey => "Inventory.Title";
    public ObservableCollection<ProductDto> Products { get; } = [];
    public ObservableCollection<InventoryAdjustmentTypeOption> AdjustmentTypes { get; } = [];
    public ObservableCollection<StockMovementRow> Movements { get; } = [];
    public ObservableCollection<StockCountDraftRow> CountLines { get; } = [];

    [ObservableProperty] private ProductDto? _selectedProduct;
    partial void OnSelectedProductChanged(ProductDto? value) => _ = ReloadMovementsAsync();
    [ObservableProperty] private InventoryAdjustmentTypeOption? _selectedAdjustmentType;
    [ObservableProperty] private string _quantity = string.Empty;
    [ObservableProperty] private string _unitCost = string.Empty;
    [ObservableProperty] private string _reason = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] private string _countedQuantity = string.Empty;
    [ObservableProperty] private string _countDescription = string.Empty;

    public override Task LoadAsync() => RunAsync(async () =>
    {
        var products = await Api.GetProductsAsync();
        Products.Clear(); foreach (var product in products.Where(item => item.IsStockTracked && item.IsActive)) Products.Add(product);
        CountLines.Clear(); foreach (var product in Products) CountLines.Add(new StockCountDraftRow(product));
        AdjustmentTypes.Clear();
        foreach (var code in new[] { "Increase", "Decrease", "Damage", "Expiry" })
            AdjustmentTypes.Add(new InventoryAdjustmentTypeOption(code, AdjustmentTypeLabel(code)));
        SelectedAdjustmentType ??= AdjustmentTypes.FirstOrDefault();
        await ReloadMovementsAsync();
    });

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private Task SaveAdjustmentAsync() => RunAsync(async () =>
    {
        if (SelectedProduct is null || SelectedAdjustmentType is null || !Formatters.TryParseQuantity(Quantity, out var quantity) || quantity <= 0)
        {
            ShowErrorKey("Inventory.AdjustmentInvalid"); return;
        }
        long? cost = null;
        if (!string.IsNullOrWhiteSpace(UnitCost))
        {
            if (!Formatters.TryParseMoney(UnitCost, out var parsed) || parsed < 0) { ShowErrorKey("Validation.PriceInvalid"); return; }
            cost = parsed;
        }
        if (SelectedAdjustmentType.Code == "Increase" && cost is null) { ShowErrorKey("Inventory.CostRequired"); return; }
        var productId = SelectedProduct.Id;
        var result = await Api.CreateStockAdjustmentAsync(new CreateStockAdjustmentRequest(SelectedAdjustmentType.Code,
            Reason, [new StockAdjustmentLineRequest(productId, quantity, cost, Notes)], Notes));
        ShowStatusKey("Inventory.AdjustmentSaved", result.DocumentNumber);
        Quantity = string.Empty; UnitCost = string.Empty; Reason = string.Empty; Notes = string.Empty;
        var fresh = await Api.GetProductsAsync();
        Products.Clear(); foreach (var product in fresh.Where(item => item.IsStockTracked && item.IsActive)) Products.Add(product);
        SelectedProduct = Products.FirstOrDefault(item => item.Id == productId);
        await ReloadMovementsAsync();
        NotifyDataChanged();
    });

    [RelayCommand]
    private Task ReconcileCountAsync() => RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(CountDescription))
        {
            ShowErrorKey("Inventory.CountInvalid"); return;
        }
        var lines = new List<StockCountLineRequest>();
        foreach (var line in CountLines.Where(item => !string.IsNullOrWhiteSpace(item.CountedQuantityText)))
        {
            if (!Formatters.TryParseQuantity(line.CountedQuantityText, out var counted) || counted < 0)
            {
                ShowErrorKey("Inventory.CountInvalid"); return;
            }
            lines.Add(new StockCountLineRequest(line.ProductId, counted));
        }
        if (lines.Count == 0)
        {
            ShowErrorKey("Inventory.CountInvalid"); return;
        }
        var result = await Api.ReconcileStockCountAsync(new CreateStockCountRequest(CountDescription.Trim(),
            lines));
        ShowStatusKey("Inventory.CountSaved", result.DocumentNumber, result.VarianceCount);
        CountedQuantity = string.Empty; CountDescription = string.Empty;
        var fresh = await Api.GetProductsAsync();
        Products.Clear(); foreach (var product in fresh.Where(item => item.IsStockTracked && item.IsActive)) Products.Add(product);
        CountLines.Clear(); foreach (var product in Products) CountLines.Add(new StockCountDraftRow(product));
        await ReloadMovementsAsync();
        NotifyDataChanged();
    });

    private async Task ReloadMovementsAsync()
    {
        var rows = await Api.GetStockMovementsAsync(SelectedProduct?.Id);
        Movements.Clear();
        foreach (var row in rows)
        {
            var product = Products.FirstOrDefault(item => item.Id == row.ProductId);
            var unitSymbol = product?.BaseUnitSymbol ?? string.Empty;
            var delta = row.QuantityInMilli > 0 ? $"+{Formatters.QuantityWithUnit(row.QuantityInMilli, unitSymbol)}"
                : $"−{Formatters.QuantityWithUnit(row.QuantityOutMilli, unitSymbol)}";
            Movements.Add(new StockMovementRow(row.ProductName,
                MovementTypeLabel(row.MovementType), delta,
                Formatters.QuantityWithUnit(row.BalanceAfterMilli, unitSymbol), Formatters.Money(row.TotalCostPaisa),
                row.SourceDocumentNumber ?? string.Empty));
        }
    }

    private static string AdjustmentTypeLabel(string code) => code switch
    {
        "Increase" => Loc.Get("Inventory.Type.Increase"),
        "Decrease" => Loc.Get("Inventory.Type.Decrease"),
        "Damage" => Loc.Get("Inventory.Type.Damage"),
        "Expiry" => Loc.Get("Inventory.Type.Expiry"),
        _ => code
    };

    private static string MovementTypeLabel(string code) => code switch
    {
        "Opening" => Loc.Get("Inventory.Movement.Opening"),
        "Purchase" => Loc.Get("Inventory.Movement.Purchase"),
        "Sale" => Loc.Get("Inventory.Movement.Sale"),
        "SaleReturn" => Loc.Get("Inventory.Movement.SaleReturn"),
        "PurchaseReturn" => Loc.Get("Inventory.Movement.PurchaseReturn"),
        "AdjustmentIncrease" => Loc.Get("Inventory.Movement.AdjustmentIncrease"),
        "AdjustmentDecrease" => Loc.Get("Inventory.Movement.AdjustmentDecrease"),
        "Damage" => Loc.Get("Inventory.Movement.Damage"),
        "Expiry" => Loc.Get("Inventory.Movement.Expiry"),
        "TransferOut" => Loc.Get("Inventory.Movement.TransferOut"),
        "TransferIn" => Loc.Get("Inventory.Movement.TransferIn"),
        "StockCountGain" => Loc.Get("Inventory.Movement.StockCountGain"),
        "StockCountLoss" => Loc.Get("Inventory.Movement.StockCountLoss"),
        _ => code
    };
}
