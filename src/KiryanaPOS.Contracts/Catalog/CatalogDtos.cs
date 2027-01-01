namespace KiryanaPOS.Contracts.Catalog;

public sealed record ProductUnitAdminDto(Guid Id, Guid UnitId, string UnitName, string UnitSymbol,
    long ConversionNumerator, long ConversionDenominator, bool IsDefaultSaleUnit, bool IsDefaultPurchaseUnit,
    long SalePricePaisa, string? Barcode, string? BarcodeType);

public sealed record SaveProductUnitRequest(Guid? Id, Guid UnitId, long ConversionNumerator, long ConversionDenominator,
    bool IsDefaultSaleUnit, bool IsDefaultPurchaseUnit, long SalePricePaisa, string? Barcode, string? BarcodeType);

public sealed record ProductBarcodeDto(Guid Id, Guid ProductUnitId, string Barcode, string BarcodeType, bool IsPrimary, bool IsActive);
public sealed record ProductBarcodeLookupDto(ProductDto Product, ProductUnitAdminDto Unit);
public sealed record SaveProductBarcodeRequest(Guid? Id, Guid ProductUnitId, string Barcode, string BarcodeType, bool IsPrimary, bool IsActive = true);

public sealed record ProductPriceDto(
    Guid Id,
    Guid ProductId,
    Guid ProductUnitId,
    string UnitName,
    string UnitSymbol,
    string PriceType,
    long AmountPaisa,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc,
    bool IsActive);
public sealed record SaveProductPriceRequest(Guid ProductUnitId, string PriceType, long AmountPaisa);

public sealed record ProductImageDto(
    Guid Id,
    Guid ProductId,
    string RelativePath,
    string ContentType,
    long ByteSize,
    string Sha256,
    string? AltText,
    int SortOrder,
    bool IsPrimary);

public sealed record ProductImageContentDto(
    byte[] Content,
    string ContentType,
    string Sha256);

public sealed record SaveProductImageRequest(
    string FileName,
    string ContentType,
    string Base64Content,
    string? AltText = null,
    bool IsPrimary = false);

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
    bool IsActive,
    Guid? BrandId = null,
    string? BrandName = null,
    string? Barcode = null,
    string? BaseUnitName = null,
    string? BaseUnitSymbol = null,
    bool IsBatchTracked = false,
    bool IsExpiryTracked = false,
    IReadOnlyList<ProductTranslationDto>? Translations = null);

public sealed record ProductTranslationDto(
    string LanguageCode,
    string Name,
    string? ShortName = null,
    string? Description = null,
    string? Keywords = null,
    bool IsActive = true);

public sealed record SaveProductTranslationRequest(
    string LanguageCode,
    string Name,
    string? ShortName = null,
    string? Description = null,
    string? Keywords = null,
    bool IsActive = true);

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
    long OpeningUnitCostPaisa = 0,
    Guid? BrandId = null,
    string? Barcode = null,
    bool IsBatchTracked = false,
    bool IsExpiryTracked = false,
    string? OpeningBatchNumber = null,
    DateOnly? OpeningManufacturingDate = null,
    DateOnly? OpeningExpiryDate = null,
    IReadOnlyList<SaveProductTranslationRequest>? Translations = null);

public sealed record SaveProductResultDto(Guid Id, string Sku, string Name, bool Created);
