using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Core;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Persistence;

internal static class CatalogConfiguration
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<Category>(e =>
        {
            e.ToTable("Categories");
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 32);
            e.Text(x => x.Name, 128);
            e.OptionalText(x => x.Description, 512);
            e.Property(x => x.SortOrder).HasDefaultValue(0);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.HasIndex(x => new { x.StoreId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.ParentCategoryId });
            e.HasIndex(x => new { x.StoreId, x.Name });
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Category), x => x.ParentCategoryId);
        });

        b.Entity<Brand>(e =>
        {
            e.ToTable("Brands");
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 32);
            e.Text(x => x.Name, 128);
            e.OptionalText(x => x.Description, 512);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.HasIndex(x => new { x.StoreId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.Name });
            e.HasFk(typeof(Store), x => x.StoreId);
        });

        b.Entity<Unit>(e =>
        {
            e.ToTable("Units", t =>
                t.HasCheckConstraint("CK_Units_Dimension", "\"Dimension\" IN ('Count','Mass','Volume','Length','Other')"));
            e.HasKey(x => x.Id);
            e.Text(x => x.Code, 16);
            e.Text(x => x.Name, 64);
            e.Text(x => x.Symbol, 16);
            e.Enum(x => x.Dimension, 16);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<Product>(e =>
        {
            e.ToTable("Products", t =>
            {
                t.HasCheckConstraint("CK_Products_TaxRate", "\"TaxRateBasisPoints\" BETWEEN 0 AND 10000");
                t.HasCheckConstraint("CK_Products_ExpiryNeedsBatch", "\"IsExpiryTracked\" = 0 OR \"IsBatchTracked\" = 1");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.Sku, 64);
            e.Text(x => x.Name, 200);
            e.OptionalText(x => x.Description, 1000);
            e.Property(x => x.IsStockTracked).HasDefaultValue(true);
            e.Property(x => x.IsBatchTracked).HasDefaultValue(false);
            e.Property(x => x.IsExpiryTracked).HasDefaultValue(false);
            e.Property(x => x.TaxRateBasisPoints).HasDefaultValue(0);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.Property(x => x.IsDeleted).HasDefaultValue(false);
            e.HasIndex(x => new { x.StoreId, x.Sku }).IsUnique();
            e.HasIndex(x => new { x.StoreId, x.Name });
            e.HasIndex(x => new { x.StoreId, x.IsActive, x.IsDeleted });
            e.HasIndex(x => x.CategoryId);
            e.HasIndex(x => x.BrandId);
            e.HasIndex(x => x.BaseUnitId);
            e.HasFk(typeof(Store), x => x.StoreId);
            e.HasFk(typeof(Category), x => x.CategoryId);
            e.HasFk(typeof(Brand), x => x.BrandId);
            e.HasFk(typeof(Unit), x => x.BaseUnitId);
        });

        b.Entity<ProductTranslation>(e =>
        {
            e.ToTable("ProductTranslations");
            e.HasKey(x => x.Id);
            e.Text(x => x.LanguageCode, 8);
            e.Text(x => x.Name, 200);
            e.OptionalText(x => x.ShortName, 100);
            e.OptionalText(x => x.Description, 1000);
            e.OptionalText(x => x.Keywords, 256);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => new { x.ProductId, x.LanguageCode }).IsUnique();
            e.HasIndex(x => new { x.LanguageCode, x.Name });
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(Language), x => x.LanguageCode);
        });

        b.Entity<ProductUnit>(e =>
        {
            e.ToTable("ProductUnits", t =>
            {
                t.HasCheckConstraint("CK_ProductUnits_Numerator", "\"ConversionNumerator\" > 0");
                t.HasCheckConstraint("CK_ProductUnits_Denominator", "\"ConversionDenominator\" > 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.ConversionNumerator).HasDefaultValue(1L);
            e.Property(x => x.ConversionDenominator).HasDefaultValue(1L);
            e.Property(x => x.IsBaseUnit).HasDefaultValue(false);
            e.Property(x => x.IsDefaultSaleUnit).HasDefaultValue(false);
            e.Property(x => x.IsDefaultPurchaseUnit).HasDefaultValue(false);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => new { x.ProductId, x.UnitId }).IsUnique();
            // Named index overloads are required when several filtered indexes share the same columns.
            e.HasIndex(x => x.ProductId, "UX_ProductUnits_OneBaseUnitPerProduct")
                .IsUnique().HasFilter("\"IsBaseUnit\" = 1");
            e.HasIndex(x => x.ProductId, "UX_ProductUnits_OneDefaultSaleUnitPerProduct")
                .IsUnique().HasFilter("\"IsDefaultSaleUnit\" = 1");
            e.HasIndex(x => x.ProductId, "UX_ProductUnits_OneDefaultPurchaseUnitPerProduct")
                .IsUnique().HasFilter("\"IsDefaultPurchaseUnit\" = 1");
            e.HasIndex(x => x.UnitId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(Unit), x => x.UnitId);
        });

        b.Entity<ProductBarcode>(e =>
        {
            e.ToTable("ProductBarcodes", t =>
                t.HasCheckConstraint("CK_ProductBarcodes_BarcodeNotEmpty", "length(\"Barcode\") > 0"));
            e.HasKey(x => x.Id);
            e.Text(x => x.Barcode, 64);
            e.Enum(x => x.BarcodeType, 16);
            e.Property(x => x.IsPrimary).HasDefaultValue(false);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => x.Barcode).IsUnique();
            e.HasIndex(x => new { x.ProductId, x.ProductUnitId }).IsUnique()
                .HasFilter("\"IsPrimary\" = 1")
                .HasDatabaseName("UX_ProductBarcodes_OnePrimaryPerProductUnit");
            e.HasIndex(x => x.ProductId);
            e.HasIndex(x => x.ProductUnitId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(ProductUnit), x => x.ProductUnitId);
        });

        b.Entity<ProductPrice>(e =>
        {
            e.ToTable("ProductPrices", t =>
            {
                t.HasCheckConstraint("CK_ProductPrices_AmountNonNegative", "\"AmountPaisa\" >= 0");
                t.HasCheckConstraint("CK_ProductPrices_EffectiveRange",
                    "\"EffectiveToUtc\" IS NULL OR \"EffectiveToUtc\" > \"EffectiveFromUtc\"");
            });
            e.HasKey(x => x.Id);
            e.Enum(x => x.PriceType, 16);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => new { x.ProductUnitId, x.PriceType, x.EffectiveFromUtc }).IsUnique();
            e.HasIndex(x => new { x.ProductId, x.IsActive });
            e.HasIndex(x => x.ProductUnitId);
            e.HasFk(typeof(Product), x => x.ProductId);
            e.HasFk(typeof(ProductUnit), x => x.ProductUnitId);
        });

        b.Entity<ProductImage>(e =>
        {
            e.ToTable("ProductImages", t =>
            {
                t.HasCheckConstraint("CK_ProductImages_ByteSizePositive", "\"ByteSize\" > 0");
                t.HasCheckConstraint("CK_ProductImages_Sha256Length", "length(\"Sha256\") = 64");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.RelativePath, 512);
            e.Text(x => x.ContentType, 64);
            e.Text(x => x.Sha256, 64);
            e.OptionalText(x => x.AltText, 256);
            e.Property(x => x.SortOrder).HasDefaultValue(0);
            e.Property(x => x.IsPrimary).HasDefaultValue(false);
            e.HasIndex(x => x.ProductId).IsUnique().HasFilter("\"IsPrimary\" = 1")
                .HasDatabaseName("UX_ProductImages_OnePrimaryPerProduct");
            e.HasIndex(x => x.ProductId);
            e.HasFk(typeof(Product), x => x.ProductId);
        });

        b.Entity<ProductBatch>(e =>
        {
            e.ToTable("ProductBatches", t =>
            {
                t.HasCheckConstraint("CK_ProductBatches_NonNegativeQuantities",
                    "\"ReceivedQuantityMilli\" >= 0 AND \"RemainingQuantityMilli\" >= 0");
                t.HasCheckConstraint("CK_ProductBatches_ExpiryRange",
                    "\"ManufacturingDate\" IS NULL OR \"ExpiryDate\" IS NULL OR \"ExpiryDate\" >= \"ManufacturingDate\"");
            });
            e.HasKey(x => x.Id);
            e.Text(x => x.BatchNumber, 64);
            e.Property(x => x.ReceivedQuantityMilli).HasDefaultValue(0L);
            e.Property(x => x.RemainingQuantityMilli).HasDefaultValue(0L);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => new { x.BranchId, x.ProductId, x.BatchNumber }).IsUnique();
            e.HasIndex(x => new { x.BranchId, x.ProductId, x.ExpiryDate });
            e.HasIndex(x => x.ExpiryDate);
            e.HasIndex(x => x.ProductId);
            e.HasFk(typeof(Branch), x => x.BranchId);
            e.HasFk(typeof(Product), x => x.ProductId);
        });
    }
}
