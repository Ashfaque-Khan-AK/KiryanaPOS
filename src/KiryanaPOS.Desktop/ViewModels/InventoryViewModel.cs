using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record InventoryAdjustmentTypeOption(string Code, string Label);
public sealed record StockMovementRow(string ProductName, string MovementType, string QuantityText, string BalanceText, string CostText, string DocumentNumber);
public sealed record StockTransferRow(
    Guid Id,
    string DocumentNumber,
    string DateText,
    string RouteText,
    string ItemsText,
    string CostText,
    string StatusText,
    bool CanDispatch,
    bool CanReceive);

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
    public ObservableCollection<BranchOptionDto> TransferBranches { get; } = [];
    public ObservableCollection<StockTransferRow> Transfers { get; } = [];
    private Guid _currentBranchId;

    [ObservableProperty] private ProductDto? _selectedProduct;
    partial void OnSelectedProductChanged(ProductDto? value) => _ = ReloadMovementsAsync();
    [ObservableProperty] private InventoryAdjustmentTypeOption? _selectedAdjustmentType;
    [ObservableProperty] private string _quantity = string.Empty;
    [ObservableProperty] private string _unitCost = string.Empty;
    [ObservableProperty] private string _reason = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] private string _countedQuantity = string.Empty;
    [ObservableProperty] private string _countDescription = string.Empty;
    [ObservableProperty] private BranchOptionDto? _selectedDestinationBranch;
    [ObservableProperty] private ProductDto? _selectedTransferProduct;
    [ObservableProperty] private string _transferQuantity = string.Empty;
    [ObservableProperty] private string _transferNotes = string.Empty;
    [ObservableProperty] private bool _hasTransfers;
    [ObservableProperty] private StockTransferRow? _selectedTransfer;

    partial void OnSelectedTransferChanged(StockTransferRow? value)
    {
        OnPropertyChanged(nameof(CanDispatchSelectedTransfer));
        OnPropertyChanged(nameof(CanReceiveSelectedTransfer));
    }

    public bool CanDispatchSelectedTransfer => SelectedTransfer?.CanDispatch == true;
    public bool CanReceiveSelectedTransfer => SelectedTransfer?.CanReceive == true;

    public override Task LoadAsync() => RunAsync(async () =>
    {
        var bootstrap = await Api.GetBootstrapAsync();
        _currentBranchId = bootstrap.Store.BranchId;
        await ReloadProductsAsync();
        AdjustmentTypes.Clear();
        foreach (var code in new[] { "Increase", "Decrease", "Damage", "Expiry" })
            AdjustmentTypes.Add(new InventoryAdjustmentTypeOption(code, AdjustmentTypeLabel(code)));
        SelectedAdjustmentType ??= AdjustmentTypes.FirstOrDefault();
        var branches = await Api.GetTransferBranchesAsync();
        var destinationId = SelectedDestinationBranch?.Id;
        TransferBranches.Clear();
        foreach (var branch in branches.Where(item => item.Id != _currentBranchId))
            TransferBranches.Add(branch);
        SelectedDestinationBranch = TransferBranches.FirstOrDefault(item => item.Id == destinationId)
            ?? TransferBranches.FirstOrDefault();
        await ReloadMovementsAsync();
        await ReloadTransfersAsync();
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
        await ReloadProductsAsync();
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
        await ReloadProductsAsync();
        await ReloadMovementsAsync();
        NotifyDataChanged();
    });

    [RelayCommand]
    private Task CreateTransferAsync() => RunAsync(async () =>
    {
        if (SelectedDestinationBranch is null || SelectedTransferProduct is null
            || !Formatters.TryParseQuantity(TransferQuantity, out var quantity) || quantity <= 0)
        {
            ShowErrorKey("Inventory.TransferInvalid");
            return;
        }

        var result = await Api.CreateStockTransferAsync(new CreateStockTransferRequest(
            SelectedDestinationBranch.Id,
            [new StockTransferLineRequest(SelectedTransferProduct.Id, quantity)],
            string.IsNullOrWhiteSpace(TransferNotes) ? null : TransferNotes.Trim()));
        TransferQuantity = string.Empty;
        TransferNotes = string.Empty;
        await ReloadTransfersAsync();
        ShowStatusKey("Inventory.TransferCreated", result.DocumentNumber);
        NotifyDataChanged();
    });

    [RelayCommand]
    private Task DispatchTransferAsync() => RunAsync(async () =>
    {
        if (SelectedTransfer is not { CanDispatch: true } selected)
        {
            return;
        }

        var result = await Api.DispatchStockTransferAsync(selected.Id);
        await ReloadProductsAsync();
        await ReloadMovementsAsync();
        await ReloadTransfersAsync();
        ShowStatusKey("Inventory.TransferDispatched", result.DocumentNumber);
        NotifyDataChanged();
    });

    [RelayCommand]
    private Task ReceiveTransferAsync() => RunAsync(async () =>
    {
        if (SelectedTransfer is not { CanReceive: true } selected)
        {
            return;
        }

        var result = await Api.ReceiveStockTransferAsync(selected.Id);
        await ReloadProductsAsync();
        await ReloadMovementsAsync();
        await ReloadTransfersAsync();
        ShowStatusKey("Inventory.TransferReceived", result.DocumentNumber);
        NotifyDataChanged();
    });

    private async Task ReloadProductsAsync()
    {
        var productId = SelectedProduct?.Id;
        var transferProductId = SelectedTransferProduct?.Id;
        var products = await Api.GetProductsAsync();
        Products.Clear();
        foreach (var product in products.Where(item => item.IsStockTracked && item.IsActive)) Products.Add(product);
        CountLines.Clear();
        foreach (var product in Products) CountLines.Add(new StockCountDraftRow(product));
        SelectedProduct = Products.FirstOrDefault(item => item.Id == productId);
        SelectedTransferProduct = Products.FirstOrDefault(item => item.Id == transferProductId)
            ?? Products.FirstOrDefault();
    }

    private async Task ReloadTransfersAsync()
    {
        var selectedId = SelectedTransfer?.Id;
        var transfers = await Api.GetStockTransfersAsync();
        Transfers.Clear();
        foreach (var item in transfers)
        {
            var itemText = string.Join(", ", item.Items.Select(line =>
                $"{Formatters.QuantityWithUnit(line.QuantityMilli, line.UnitName)} {line.ProductName}"));
            Transfers.Add(new StockTransferRow(
                item.Id,
                item.DocumentNumber,
                Formatters.DateTime(item.TransferDateUtc),
                $"{item.FromBranchName} -> {item.ToBranchName}",
                itemText,
                Formatters.Money(item.Items.Sum(line => line.TotalCostPaisa)),
                DisplayText.Status(item.Status),
                string.Equals(item.Status, "Draft", StringComparison.OrdinalIgnoreCase) && item.FromBranchId == _currentBranchId,
                string.Equals(item.Status, "InTransit", StringComparison.OrdinalIgnoreCase) && item.ToBranchId == _currentBranchId));
        }

        SelectedTransfer = Transfers.FirstOrDefault(item => item.Id == selectedId);
        HasTransfers = Transfers.Count > 0;
    }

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
        "PurchaseReturnReversal" => Loc.Get("Inventory.Movement.PurchaseReturnReversal"),
        "StockCountGain" => Loc.Get("Inventory.Movement.StockCountGain"),
        "StockCountLoss" => Loc.Get("Inventory.Movement.StockCountLoss"),
        _ => code
    };
}
