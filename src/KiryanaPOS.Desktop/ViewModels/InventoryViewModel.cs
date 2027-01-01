using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.Desktop.ViewModels;

public sealed record InventoryAdjustmentTypeOption(string Code, string Label);
public sealed record StockMovementRow(string ProductName, string MovementType, string QuantityText, string BalanceText, string CostText, string DocumentNumber, string BatchText = "");
public sealed record BatchOption(Guid? Id, string Label);
public sealed record BatchRow(
    Guid Id,
    Guid ProductId,
    string ProductName,
    string BatchNumber,
    string DatesText,
    string RemainingText,
    bool IsExpired);
public sealed record StockTransferRow(
    Guid Id,
    string DocumentNumber,
    string DateText,
    string RouteText,
    string ItemsText,
    string CostText,
    string StatusText,
    bool CanDispatch,
    bool CanReceive,
    bool CanCancel,
    IReadOnlyList<StockTransferItemDto> Items);

public sealed partial class TransferReceiveRow : ObservableObject
{
    public TransferReceiveRow(StockTransferItemDto item)
    {
        ItemId = item.Id;
        RemainingMilli = item.RemainingQuantityMilli;
        Label = $"{item.ProductName} · {Formatters.QuantityWithUnit(item.RemainingQuantityMilli, item.UnitName)}"
            + (string.IsNullOrWhiteSpace(item.BatchNumber) ? string.Empty : $" [{item.BatchNumber}]");
        _receiveQuantityText = Formatters.InputQuantity(item.RemainingQuantityMilli);
    }

    public Guid ItemId { get; }
    public long RemainingMilli { get; }
    public string Label { get; }

    [ObservableProperty]
    private string _receiveQuantityText;
}

public sealed partial class StockCountDraftRow : ObservableObject
{
    public StockCountDraftRow(ProductDto product)
    {
        ProductId = product.Id;
        ProductName = product.Name;
        SystemQuantityText = Formatters.QuantityWithUnit(product.StockQuantityMilli, product.BaseUnitSymbol ?? product.UnitSymbol);
    }

    public StockCountDraftRow(ProductDto product, ProductBatchDto batch)
    {
        ProductId = product.Id;
        ProductBatchId = batch.Id;
        ProductName = $"{product.Name} · {batch.BatchNumber}";
        SystemQuantityText = Formatters.QuantityWithUnit(batch.RemainingQuantityMilli, product.BaseUnitSymbol ?? product.UnitSymbol);
    }

    public Guid ProductId { get; }
    public Guid? ProductBatchId { get; }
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
    public ObservableCollection<TransferReceiveRow> TransferReceiveLines { get; } = [];
    public ObservableCollection<BatchOption> AdjustmentBatchOptions { get; } = [];
    public ObservableCollection<BatchOption> TransferBatchOptions { get; } = [];
    public ObservableCollection<BatchRow> ProductBatches { get; } = [];
    public ObservableCollection<BatchRow> ExpiringBatches { get; } = [];
    public ObservableCollection<BatchRow> ExpiredBatches { get; } = [];
    private Guid _currentBranchId;

    [ObservableProperty] private ProductDto? _selectedProduct;
    partial void OnSelectedProductChanged(ProductDto? value) =>
        _ = RunAsync(async () =>
        {
            await ReloadMovementsAsync();
            await ReloadProductBatchesAsync();
        });
    [ObservableProperty] private InventoryAdjustmentTypeOption? _selectedAdjustmentType;
    [ObservableProperty] private BatchOption? _selectedAdjustmentBatch;
    [ObservableProperty] private string _quantity = string.Empty;
    [ObservableProperty] private string _unitCost = string.Empty;
    [ObservableProperty] private string _reason = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] private string _batchNumber = string.Empty;
    [ObservableProperty] private string _manufacturingDate = string.Empty;
    [ObservableProperty] private string _expiryDate = string.Empty;
    [ObservableProperty] private string _countedQuantity = string.Empty;
    [ObservableProperty] private string _countDescription = string.Empty;
    [ObservableProperty] private BranchOptionDto? _selectedDestinationBranch;
    [ObservableProperty] private ProductDto? _selectedTransferProduct;
    partial void OnSelectedTransferProductChanged(ProductDto? value) => _ = ReloadTransferBatchesAsync();
    [ObservableProperty] private BatchOption? _selectedTransferBatch;
    [ObservableProperty] private string _transferQuantity = string.Empty;
    [ObservableProperty] private string _transferNotes = string.Empty;
    [ObservableProperty] private bool _hasTransfers;
    [ObservableProperty] private bool _hasProductBatches;
    [ObservableProperty] private bool _hasExpiringBatches;
    [ObservableProperty] private bool _hasExpiredBatches;
    [ObservableProperty] private bool _hasReceivableLines;
    [ObservableProperty] private StockTransferRow? _selectedTransfer;

    partial void OnSelectedTransferChanged(StockTransferRow? value)
    {
        RebuildTransferReceiveLines(value);
        OnPropertyChanged(nameof(CanDispatchSelectedTransfer));
        OnPropertyChanged(nameof(CanReceiveSelectedTransfer));
        OnPropertyChanged(nameof(CanCancelSelectedTransfer));
    }

    public bool CanDispatchSelectedTransfer => SelectedTransfer?.CanDispatch == true;
    public bool CanReceiveSelectedTransfer => SelectedTransfer?.CanReceive == true;
    public bool CanCancelSelectedTransfer => SelectedTransfer?.CanCancel == true;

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
        await ReloadProductBatchesAsync();
        await ReloadTransferBatchesAsync();
        await ReloadBatchReportAsync();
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
        if (!TryParseOptionalDate(ManufacturingDate, out var manufacturingDate)
            || !TryParseOptionalDate(ExpiryDate, out var expiryDate))
        {
            ShowErrorKey("Validation.DateInvalid");
            return;
        }

        var batchNumber = string.IsNullOrWhiteSpace(BatchNumber) ? null : BatchNumber.Trim();
        var selectedBatchId = SelectedAdjustmentBatch?.Id;
        if (SelectedProduct.IsBatchTracked && SelectedAdjustmentType.Code == "Increase")
        {
            if (selectedBatchId is null && batchNumber is null)
            {
                ShowErrorKey("Validation.BatchNumberRequired");
                return;
            }
            if (selectedBatchId is null && SelectedProduct.IsExpiryTracked && expiryDate is null)
            {
                ShowErrorKey("Validation.ExpiryDateRequired");
                return;
            }
        }
        var productId = SelectedProduct.Id;
        var result = await Api.CreateStockAdjustmentAsync(new CreateStockAdjustmentRequest(SelectedAdjustmentType.Code,
            Reason, [new StockAdjustmentLineRequest(productId, quantity, cost, Notes, selectedBatchId, batchNumber, manufacturingDate, expiryDate)], Notes));
        ShowStatusKey("Inventory.AdjustmentSaved", result.DocumentNumber);
        Quantity = string.Empty; UnitCost = string.Empty; Reason = string.Empty; Notes = string.Empty;
        BatchNumber = string.Empty; ManufacturingDate = string.Empty; ExpiryDate = string.Empty;
        await ReloadProductsAsync();
        await ReloadMovementsAsync();
        await ReloadBatchReportAsync();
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
            lines.Add(new StockCountLineRequest(line.ProductId, counted, null, line.ProductBatchId));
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
        await ReloadBatchReportAsync();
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
            [new StockTransferLineRequest(SelectedTransferProduct.Id, quantity, null, SelectedTransferBatch?.Id)],
            string.IsNullOrWhiteSpace(TransferNotes) ? null : TransferNotes.Trim()));
        TransferQuantity = string.Empty;
        TransferNotes = string.Empty;
        SelectedTransferBatch = TransferBatchOptions.FirstOrDefault();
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
        await ReloadBatchReportAsync();
        await ReloadTransfersAsync();
        ShowStatusKey("Inventory.TransferDispatched", result.DocumentNumber);
        NotifyDataChanged();
    });

    [RelayCommand]
    private Task CancelTransferAsync() => RunAsync(async () =>
    {
        if (SelectedTransfer is not { CanCancel: true } selected)
        {
            return;
        }

        var result = await Api.CancelStockTransferAsync(selected.Id);
        await ReloadProductsAsync();
        await ReloadMovementsAsync();
        await ReloadBatchReportAsync();
        await ReloadTransfersAsync();
        ShowStatusKey("Inventory.TransferCancelled", result.DocumentNumber);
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
        await ReloadBatchReportAsync();
        await ReloadTransfersAsync();
        ShowStatusKey("Inventory.TransferReceived", result.DocumentNumber);
        NotifyDataChanged();
    });

    [RelayCommand]
    private Task ReceivePartialTransferAsync() => RunAsync(async () =>
    {
        if (SelectedTransfer is not { CanReceive: true } selected)
        {
            return;
        }

        var lines = new List<ReceiveStockTransferLineRequest>();
        foreach (var row in TransferReceiveLines)
        {
            if (!Formatters.TryParseQuantity(row.ReceiveQuantityText, out var quantity) || quantity < 0)
            {
                ShowErrorKey("Inventory.TransferReceiveInvalid");
                return;
            }

            if (quantity > row.RemainingMilli)
            {
                ShowErrorKey("Inventory.TransferReceiveExceeds");
                return;
            }

            if (quantity > 0)
            {
                lines.Add(new ReceiveStockTransferLineRequest(row.ItemId, quantity));
            }
        }

        if (lines.Count == 0)
        {
            ShowErrorKey("Inventory.TransferReceiveInvalid");
            return;
        }

        var result = await Api.ReceiveStockTransferPartialAsync(selected.Id, new ReceiveStockTransferRequest(lines));
        await ReloadProductsAsync();
        await ReloadMovementsAsync();
        await ReloadBatchReportAsync();
        await ReloadTransfersAsync();
        if (string.Equals(result.Status, "Partial", StringComparison.OrdinalIgnoreCase))
        {
            ShowStatusKey("Inventory.TransferPartiallyReceived", result.DocumentNumber);
        }
        else
        {
            ShowStatusKey("Inventory.TransferReceived", result.DocumentNumber);
        }

        NotifyDataChanged();
    });

    private void RebuildTransferReceiveLines(StockTransferRow? transfer)
    {
        TransferReceiveLines.Clear();
        if (transfer is not { CanReceive: true })
        {
            HasReceivableLines = false;
            return;
        }

        foreach (var item in transfer.Items.Where(item => item.RemainingQuantityMilli > 0))
        {
            TransferReceiveLines.Add(new TransferReceiveRow(item));
        }

        HasReceivableLines = TransferReceiveLines.Count > 0;
    }

    private async Task ReloadProductsAsync()
    {
        var productId = SelectedProduct?.Id;
        var transferProductId = SelectedTransferProduct?.Id;
        var products = await Api.GetProductsAsync();
        Products.Clear();
        foreach (var product in products.Where(item => item.IsStockTracked && item.IsActive)) Products.Add(product);
        CountLines.Clear();
        foreach (var product in Products)
        {
            if (!product.IsBatchTracked)
            {
                CountLines.Add(new StockCountDraftRow(product));
                continue;
            }

            var productBatches = await Api.GetBatchesAsync(product.Id, includeEmpty: true);
            foreach (var batch in productBatches.Where(item => item.IsActive || item.RemainingQuantityMilli > 0))
            {
                CountLines.Add(new StockCountDraftRow(product, batch));
            }
        }

        SelectedProduct = Products.FirstOrDefault(item => item.Id == productId);
        SelectedTransferProduct = Products.FirstOrDefault(item => item.Id == transferProductId)
            ?? Products.FirstOrDefault();
    }

    private async Task ReloadProductBatchesAsync()
    {
        var selectedBatchId = SelectedAdjustmentBatch?.Id;
        ProductBatches.Clear();
        AdjustmentBatchOptions.Clear();
        AdjustmentBatchOptions.Add(new BatchOption(null, Loc.Get("Inventory.BatchAuto")));
        SelectedAdjustmentBatch = AdjustmentBatchOptions[0];
        HasProductBatches = false;
        if (SelectedProduct is not { IsBatchTracked: true } selected)
        {
            return;
        }

        var batches = await Api.GetBatchesAsync(selected.Id, includeEmpty: true);
        foreach (var batch in batches.OrderBy(item => item.ExpiryDate is null).ThenBy(item => item.ExpiryDate).ThenBy(item => item.BatchNumber))
        {
            ProductBatches.Add(ToBatchRow(batch));
            AdjustmentBatchOptions.Add(new BatchOption(batch.Id, BatchLabel(batch)));
        }

        SelectedAdjustmentBatch = AdjustmentBatchOptions.FirstOrDefault(item => item.Id == selectedBatchId)
            ?? AdjustmentBatchOptions.FirstOrDefault();
        HasProductBatches = ProductBatches.Count > 0;
    }

    private async Task ReloadTransferBatchesAsync()
    {
        var selectedBatchId = SelectedTransferBatch?.Id;
        TransferBatchOptions.Clear();
        TransferBatchOptions.Add(new BatchOption(null, Loc.Get("Inventory.BatchAuto")));
        if (SelectedTransferProduct is not { IsBatchTracked: true } selected)
        {
            SelectedTransferBatch = TransferBatchOptions[0];
            return;
        }

        var batches = await Api.GetBatchesAsync(selected.Id, includeEmpty: false);
        foreach (var batch in batches.OrderBy(item => item.ExpiryDate is null).ThenBy(item => item.ExpiryDate).ThenBy(item => item.BatchNumber))
        {
            TransferBatchOptions.Add(new BatchOption(batch.Id, BatchLabel(batch)));
        }

        SelectedTransferBatch = TransferBatchOptions.FirstOrDefault(item => item.Id == selectedBatchId)
            ?? TransferBatchOptions.FirstOrDefault();
    }

    private async Task ReloadBatchReportAsync()
    {
        var report = await Api.GetBatchReportAsync(30);
        ExpiringBatches.Clear();
        ExpiredBatches.Clear();
        foreach (var batch in report.ExpiringBatches) ExpiringBatches.Add(ToBatchRow(batch));
        foreach (var batch in report.ExpiredBatches) ExpiredBatches.Add(ToBatchRow(batch));
        HasExpiringBatches = ExpiringBatches.Count > 0;
        HasExpiredBatches = ExpiredBatches.Count > 0;
    }

    private static BatchRow ToBatchRow(ProductBatchDto batch)
    {
        var dates = $"{Loc.Get("Inventory.ManufacturingShort")} {batch.ManufacturingDate?.ToString("yyyy-MM-dd") ?? "-"} · {Loc.Get("Inventory.ExpiryShort")} {batch.ExpiryDate?.ToString("yyyy-MM-dd") ?? "-"}";
        return new BatchRow(
            batch.Id,
            batch.ProductId,
            batch.ProductName,
            batch.BatchNumber,
            dates,
            Formatters.QuantityWithUnit(batch.RemainingQuantityMilli, string.Empty),
            batch.IsExpired);
    }

    private static string BatchLabel(ProductBatchDto batch) =>
        $"{batch.BatchNumber} · {Formatters.QuantityWithUnit(batch.RemainingQuantityMilli, string.Empty)} · {batch.ExpiryDate?.ToString("yyyy-MM-dd") ?? Loc.Get("Inventory.NoExpiry")}";

    private async Task ReloadTransfersAsync()
    {
        var selectedId = SelectedTransfer?.Id;
        var transfers = await Api.GetStockTransfersAsync();
        Transfers.Clear();
        foreach (var item in transfers)
        {
            var itemText = string.Join(", ", item.Items.Select(line =>
                $"{Formatters.QuantityWithUnit(line.QuantityMilli, line.UnitName)} {line.ProductName}"
                + (string.IsNullOrWhiteSpace(line.BatchNumber) ? string.Empty : $" [{line.BatchNumber}]")));
            Transfers.Add(new StockTransferRow(
                item.Id,
                item.DocumentNumber,
                Formatters.DateTime(item.TransferDateUtc),
                $"{item.FromBranchName} -> {item.ToBranchName}",
                itemText,
                Formatters.Money(item.Items.Sum(line => line.TotalCostPaisa)),
                DisplayText.Status(item.Status),
                string.Equals(item.Status, "Draft", StringComparison.OrdinalIgnoreCase) && item.FromBranchId == _currentBranchId,
                (string.Equals(item.Status, "InTransit", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(item.Status, "Partial", StringComparison.OrdinalIgnoreCase))
                && item.ToBranchId == _currentBranchId,
                (string.Equals(item.Status, "Draft", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(item.Status, "InTransit", StringComparison.OrdinalIgnoreCase))
                && item.FromBranchId == _currentBranchId,
                item.Items));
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
                row.SourceDocumentNumber ?? string.Empty,
                string.IsNullOrWhiteSpace(row.BatchNumber) ? string.Empty : $"{Loc.Get("Inventory.Batch")}: {row.BatchNumber}"));
        }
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
        "TransferCancelled" => Loc.Get("Inventory.Movement.TransferCancelled"),
        "PurchaseReturnReversal" => Loc.Get("Inventory.Movement.PurchaseReturnReversal"),
        "StockCountGain" => Loc.Get("Inventory.Movement.StockCountGain"),
        "StockCountLoss" => Loc.Get("Inventory.Movement.StockCountLoss"),
        _ => code
    };
}
