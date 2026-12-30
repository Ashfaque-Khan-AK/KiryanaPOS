namespace KiryanaPOS.Contracts.Catalog;

public sealed record ProductDto(
    Guid Id,
    string Sku,
    string Name,
    Guid? CategoryId,
    string? CategoryName,
    Guid BaseUnitId,
    Guid DefaultProductUnitId,
    string UnitName,
    string UnitSymbol,
    long SalePricePaisa,
    long AverageCostPaisa,
    long StockQuantityMilli,
    long StockValuePaisa,
    long ReorderLevelMilli,
    bool IsLowStock,
    int TaxRateBasisPoints,
    bool IsStockTracked,
    bool IsActive);

public sealed record SaveProductRequest(
    Guid? Id,
    string Sku,
    string Name,
    Guid? CategoryId,
    Guid BaseUnitId,
    long SalePricePaisa,
    int TaxRateBasisPoints,
    long ReorderLevelMilli,
    bool IsActive,
    long OpeningQuantityMilli = 0,
    long OpeningUnitCostPaisa = 0);

public sealed record SaveProductResultDto(Guid Id, string Sku, string Name, bool Created);
