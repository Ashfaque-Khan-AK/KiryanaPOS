using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.Domain.Catalog;

/// <summary>Hierarchical product category. Cycles are prevented by the application service.</summary>
public sealed class Category : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public Guid? ParentCategoryId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Brand : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Unit of measure catalog. ProductUnits define how each unit converts to a product's base unit.</summary>
public sealed class Unit : Entity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public UnitDimension Dimension { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Product : SoftDeletableEntity
{
    public Guid StoreId { get; set; }
    public Guid? CategoryId { get; set; }
    public Guid? BrandId { get; set; }

    /// <summary>The canonical unit in which StockBalances and StockMovements are held.</summary>
    public Guid BaseUnitId { get; set; }

    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsStockTracked { get; set; } = true;
    public bool IsBatchTracked { get; set; }
    public bool IsExpiryTracked { get; set; }
    public int TaxRateBasisPoints { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Localized product name and search text. English need not be duplicated here when Product.Name is used as fallback.</summary>
public sealed class ProductTranslation : AuditableEntity
{
    public Guid ProductId { get; set; }
    public string LanguageCode { get; set; } = "en";
    public string Name { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string? Description { get; set; }
    public string? Keywords { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>
/// A sellable/purchasable unit of a product and its exact rational factor to the product's base unit.
/// Example: 1 carton = 12 bottles gives Numerator=12, Denominator=1 when the bottle is the base unit.
/// </summary>
public sealed class ProductUnit : AuditableEntity
{
    public Guid ProductId { get; set; }
    public Guid UnitId { get; set; }
    public long ConversionNumerator { get; set; } = 1;
    public long ConversionDenominator { get; set; } = 1;
    public bool IsBaseUnit { get; set; }
    public bool IsDefaultSaleUnit { get; set; }
    public bool IsDefaultPurchaseUnit { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class ProductBarcode : AuditableEntity
{
    public Guid ProductId { get; set; }
    public Guid ProductUnitId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public BarcodeType BarcodeType { get; set; } = BarcodeType.Ean13;
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Time-bounded selling or reference price for one product unit. Historical rows are never updated in place.</summary>
public sealed class ProductPrice : AuditableEntity
{
    public Guid ProductId { get; set; }
    public Guid ProductUnitId { get; set; }
    public PriceType PriceType { get; set; } = PriceType.Retail;
    public long AmountPaisa { get; set; }
    public DateTimeOffset EffectiveFromUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EffectiveToUtc { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Metadata for an image stored outside the database in the application's media directory.</summary>
public sealed class ProductImage : AuditableEntity
{
    public Guid ProductId { get; set; }
    public string RelativePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long ByteSize { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public string? AltText { get; set; }
    public int SortOrder { get; set; }
    public bool IsPrimary { get; set; }
}

/// <summary>
/// A branch-specific batch/lot. RemainingQuantityMilli is a concurrency-protected projection maintained
/// together with StockMovements; batch tracking never replaces the product-level weighted-average balance.
/// </summary>
public sealed class ProductBatch : AuditableEntity
{
    public Guid BranchId { get; set; }
    public Guid ProductId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public DateOnly? ManufacturingDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public long ReceivedQuantityMilli { get; set; }
    public long RemainingQuantityMilli { get; set; }
    public bool IsActive { get; set; } = true;
}
