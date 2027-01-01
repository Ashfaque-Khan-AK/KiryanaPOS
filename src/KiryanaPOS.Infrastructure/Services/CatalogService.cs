using System.Globalization;
using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Common;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Inventory;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

public sealed class CatalogService : ICatalogService
{
    private readonly KiryanaDbContext _db;
    private readonly INumberSequenceAllocator _allocator;

    public CatalogService(KiryanaDbContext db, INumberSequenceAllocator allocator)
    {
        _db = db;
        _allocator = allocator;
    }

    public async Task<BootstrapDto> GetBootstrapAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);

        var openSession = await _db.CashSessions
            .Where(session => session.BranchId == context.Branch.Id && session.Status == CashSessionStatus.Open)
            .OrderByDescending(session => session.OpenedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        OpenCashSessionDto? openSessionDto = null;
        if (openSession is not null)
        {
            var expected = await PostingSupport.ExpectedCashAsync(_db, openSession, cancellationToken);
            openSessionDto = new OpenCashSessionDto(
                openSession.Id,
                openSession.DocumentNumber,
                openSession.OpenedAtUtc,
                openSession.OpeningFloatPaisa,
                expected);
        }

        var store = new StoreOverviewDto(
            context.Store.Id,
            context.Store.Code,
            context.Store.Name,
            context.Branch.Id,
            context.Branch.Code,
            context.Branch.Name,
            context.Operator.FullName,
            context.Store.CurrencyCode,
            context.Store.TimeZoneId,
            context.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            openSessionDto,
            context.Store.DefaultLanguageCode);

        var units = await _db.Units
            .Where(unit => unit.IsActive)
            .OrderBy(unit => unit.Name)
            .Select(unit => new UnitDto(unit.Id, unit.Code, unit.Name, unit.Symbol, unit.Dimension.ToString()))
            .ToListAsync(cancellationToken);

        var categories = await _db.Categories
            .Where(category => category.StoreId == context.Store.Id && !category.IsDeleted && category.IsActive)
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name)
            .Select(category => new CategoryDto(category.Id, category.Code, category.Name))
            .ToListAsync(cancellationToken);

        var brands = await _db.Brands
            .Where(brand => brand.StoreId == context.Store.Id && !brand.IsDeleted && brand.IsActive)
            .OrderBy(brand => brand.Name)
            .Select(brand => new CatalogLabelDto(brand.Id, brand.Code, brand.Name, brand.Description, brand.IsActive))
            .ToListAsync(cancellationToken);

        var methods = await _db.PaymentMethods
            .Where(method => method.StoreId == context.Store.Id && !method.IsDeleted && method.IsActive)
            .OrderBy(method => method.SortOrder)
            .ThenBy(method => method.Name)
            .Select(method => new PaymentMethodDto(
                method.Id,
                method.Code,
                method.Name,
                method.Kind.ToString(),
                method.IsCashDrawer,
                method.RequiresReference))
            .ToListAsync(cancellationToken);

        var customers = await _db.Customers
            .Where(customer => customer.StoreId == context.Store.Id && !customer.IsDeleted)
            .OrderBy(customer => customer.Name)
            .Select(customer => new CustomerDto(
                customer.Id,
                customer.Code,
                customer.Name,
                customer.Phone,
                customer.AddressLine1,
                customer.CreditLimitPaisa,
                customer.BalancePaisa,
                customer.IsActive))
            .ToListAsync(cancellationToken);

        var suppliers = await _db.Suppliers
            .Where(supplier => supplier.StoreId == context.Store.Id && !supplier.IsDeleted)
            .OrderBy(supplier => supplier.Name)
            .Select(supplier => new SupplierDto(
                supplier.Id,
                supplier.Code,
                supplier.Name,
                supplier.Phone,
                supplier.AddressLine1,
                supplier.CreditLimitPaisa,
                supplier.BalancePaisa,
                supplier.IsActive))
            .ToListAsync(cancellationToken);

        return new BootstrapDto(store, units, categories, methods, customers, suppliers, brands);
    }

    public async Task<IReadOnlyList<ProductDto>> GetProductsAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var products = await _db.Products
            .Where(product => product.StoreId == context.Store.Id && !product.IsDeleted)
            .OrderBy(product => product.Name)
            .ToListAsync(cancellationToken);

        if (products.Count == 0)
        {
            return [];
        }

        var productIds = products.Select(product => product.Id).ToList();
        var units = await _db.Units.ToDictionaryAsync(unit => unit.Id, cancellationToken);

        var categories = await _db.Categories
            .Where(category => category.StoreId == context.Store.Id)
            .Select(category => new { category.Id, category.Name })
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        var brands = await _db.Brands
            .Where(brand => brand.StoreId == context.Store.Id && !brand.IsDeleted)
            .Select(brand => new { brand.Id, brand.Name })
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);

        var productUnits = await _db.ProductUnits
            .Where(unit => productIds.Contains(unit.ProductId))
            .ToListAsync(cancellationToken);
        var defaultUnits = productUnits
            .GroupBy(unit => unit.ProductId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .OrderByDescending(unit => unit.IsActive)
                    .ThenByDescending(unit => unit.IsDefaultSaleUnit)
                    .ThenByDescending(unit => unit.IsBaseUnit)
                    .ThenBy(unit => unit.CreatedAtUtc)
                    .First());

        var priceAsOf = DateTimeOffset.UtcNow;
        var prices = await _db.ProductPrices
            .Where(price => productIds.Contains(price.ProductId)
                            && price.PriceType == PriceType.Retail
                            && price.IsActive
                            && price.EffectiveFromUtc <= priceAsOf
                            && (price.EffectiveToUtc == null || price.EffectiveToUtc > priceAsOf))
            .OrderByDescending(price => price.EffectiveFromUtc)
            .ToListAsync(cancellationToken);
        var priceByUnit = prices
            .GroupBy(price => price.ProductUnitId)
            .ToDictionary(group => group.Key, group => group.First().AmountPaisa);

        var balances = await _db.StockBalances
            .Where(balance => balance.BranchId == context.Branch.Id && productIds.Contains(balance.ProductId))
            .ToDictionaryAsync(balance => balance.ProductId, cancellationToken);

        var result = new List<ProductDto>(products.Count);
        foreach (var product in products)
        {
            var defaultUnit = defaultUnits.GetValueOrDefault(product.Id);
            var unitId = defaultUnit?.UnitId ?? product.BaseUnitId;
            var unit = units.GetValueOrDefault(unitId);
            var productUnitId = defaultUnit?.Id ?? Guid.Empty;
            var salePrice = priceByUnit.GetValueOrDefault(productUnitId);
            var balance = balances.GetValueOrDefault(product.Id);
            var quantity = balance?.QuantityMilli ?? 0;
            var averageMicro = balance?.AverageCostMicroPaisa ?? 0;
            var reorder = balance?.ReorderLevelMilli ?? 0;

            result.Add(new ProductDto(
                product.Id,
                product.Sku,
                product.Name,
                product.CategoryId,
                product.CategoryId is { } categoryId ? categories.GetValueOrDefault(categoryId) : null,
                product.BaseUnitId,
                productUnitId,
                unit?.Name ?? "Unit",
                unit?.Symbol ?? string.Empty,
                salePrice,
                MoneyMath.RoundDivide(averageMicro, WeightedAverageCost.MicroPaisaPerPaisa),
                quantity,
                WeightedAverageCost.ValuePaisa(quantity, averageMicro),
                reorder,
                PostingSupport.IsLowStock(product.IsStockTracked, quantity, reorder),
                product.TaxRateBasisPoints,
                product.IsStockTracked,
                product.IsActive,
                product.BrandId,
                product.BrandId is { } brandId ? brands.GetValueOrDefault(brandId) : null,
                null,
                units.GetValueOrDefault(product.BaseUnitId)?.Name ?? "Unit",
                units.GetValueOrDefault(product.BaseUnitId)?.Symbol ?? string.Empty,
                product.IsBatchTracked,
                product.IsExpiryTracked));
        }

        return result;
    }

    public async Task<SaveProductResultDto> SaveProductAsync(SaveProductRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var sku = (request.Sku ?? string.Empty).Trim();
        var name = (request.Name ?? string.Empty).Trim();
        if (sku.Length == 0 || name.Length == 0)
        {
            throw AppException.Validation("product_required", "SKU and product name are required.");
        }

        if (sku.Length > 64 || name.Length > 200)
        {
            throw AppException.Validation("text_too_long", "SKU or product name is too long.");
        }

        if (request.SalePricePaisa < 0 || request.ReorderLevelMilli < 0 || request.OpeningQuantityMilli < 0 || request.OpeningUnitCostPaisa < 0)
        {
            throw AppException.Validation("price_invalid", "Price, reorder level and opening stock values cannot be negative.");
        }

        if (request.TaxRateBasisPoints is < 0 or > 10_000)
        {
            throw AppException.Validation("tax_rate_invalid", "Tax rate must be between 0 and 10000 basis points.");
        }

        if (request.IsExpiryTracked && !request.IsBatchTracked)
        {
            throw AppException.Validation("expiry_requires_batch", "Expiry tracking requires batch tracking.");
        }

        if (request.Id is null && request.OpeningQuantityMilli > 0 && request.IsBatchTracked)
        {
            if (string.IsNullOrWhiteSpace(request.OpeningBatchNumber))
            {
                throw AppException.Validation("batch_number_required", "Opening stock for a batch-tracked product requires a batch number.");
            }

            if (request.IsExpiryTracked && request.OpeningExpiryDate is null)
            {
                throw AppException.Validation("expiry_date_required", "Opening stock for an expiry-tracked product requires an expiry date.");
            }
        }

        var initialBarcode = request.Barcode?.Trim();
        if (initialBarcode?.Length > 64)
            throw AppException.Validation("barcode_invalid", "Barcode cannot exceed 64 characters.");

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var unit = await _db.Units.FirstOrDefaultAsync(item => item.Id == request.BaseUnitId && item.IsActive, cancellationToken)
                   ?? throw AppException.Validation("unit_invalid", "Select an active base unit.");

        if (request.CategoryId is { } categoryId)
        {
            var categoryExists = await _db.Categories.AnyAsync(
                item => item.Id == categoryId && item.StoreId == context.Store.Id && !item.IsDeleted,
                cancellationToken);
            if (!categoryExists)
            {
                throw AppException.Validation("category_invalid", "Select a valid category.");
            }
        }

        if (request.BrandId is { } brandId && !await _db.Brands.AnyAsync(
                item => item.Id == brandId && item.StoreId == context.Store.Id && !item.IsDeleted && item.IsActive,
                cancellationToken))
        {
            throw AppException.Validation("brand_invalid", "Select an active brand from this store.");
        }

        var existingSkus = await _db.Products
            .Where(item => item.StoreId == context.Store.Id)
            .Select(item => new { item.Id, item.Sku })
            .ToListAsync(cancellationToken);
        if (existingSkus.Any(item => item.Id != request.Id && string.Equals(item.Sku, sku, StringComparison.OrdinalIgnoreCase)))
        {
            throw AppException.Conflict("sku_duplicate", $"SKU '{sku}' is already in use.");
        }

        if (request.Id is null)
        {
            if (request.OpeningQuantityMilli > 0 && request.OpeningUnitCostPaisa == 0)
            {
                // Zero-cost opening stock is allowed (free samples), so this is not an error.
            }

            var periodId = request.OpeningQuantityMilli > 0
                ? await PostingSupport.EnsureOpenPeriodAsync(_db, context.Store.Id, context.BusinessDate, cancellationToken)
                : Guid.Empty;
            var accounts = request.OpeningQuantityMilli > 0
                ? await PostingSupport.GetAccountIdsAsync(_db, context.Store.Id, cancellationToken)
                : new Dictionary<string, Guid>();

            var openingTotalCost = MoneyMath.LineAmount(request.OpeningQuantityMilli, request.OpeningUnitCostPaisa);
            string? adjustmentNumber = null;
            string? journalNumber = null;
            if (request.OpeningQuantityMilli > 0)
            {
                adjustmentNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.StockAdjustment, cancellationToken);
                if (openingTotalCost > 0)
                {
                    journalNumber = await PostingSupport.ReserveNumberAsync(_db, _allocator, context, DocumentType.JournalEntry, cancellationToken);
                }
            }

            var product = new Product
            {
                StoreId = context.Store.Id,
                CategoryId = request.CategoryId,
                BrandId = request.BrandId,
                BaseUnitId = unit.Id,
                Sku = sku,
                Name = name,
                IsStockTracked = true,
                IsBatchTracked = request.IsBatchTracked,
                IsExpiryTracked = request.IsExpiryTracked,
                TaxRateBasisPoints = request.TaxRateBasisPoints,
                IsActive = request.IsActive,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id,
                RowVersion = 1
            };
            _db.Products.Add(product);

            var productUnit = new ProductUnit
            {
                ProductId = product.Id,
                UnitId = unit.Id,
                ConversionNumerator = 1,
                ConversionDenominator = 1,
                IsBaseUnit = true,
                IsDefaultSaleUnit = true,
                IsDefaultPurchaseUnit = true,
                IsActive = true,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id,
                RowVersion = 1
            };
            _db.ProductUnits.Add(productUnit);

            if (!string.IsNullOrWhiteSpace(initialBarcode))
            {
                if (await _db.ProductBarcodes.AnyAsync(item => item.Barcode == initialBarcode, cancellationToken))
                    throw AppException.Conflict("barcode_duplicate", "That barcode is already assigned to another product unit.");
                _db.ProductBarcodes.Add(new ProductBarcode
                {
                    ProductId = product.Id,
                    ProductUnitId = productUnit.Id,
                    Barcode = initialBarcode,
                    BarcodeType = BarcodeType.Internal,
                    IsPrimary = true,
                    IsActive = true,
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id,
                    RowVersion = 1
                });
            }

            _db.ProductPrices.Add(new ProductPrice
            {
                ProductId = product.Id,
                ProductUnitId = productUnit.Id,
                PriceType = PriceType.Retail,
                AmountPaisa = request.SalePricePaisa,
                EffectiveFromUtc = now,
                IsActive = true,
                CreatedAtUtc = now,
                CreatedByUserId = context.Operator.Id,
                RowVersion = 1
            });

            var balance = new StockBalance
            {
                BranchId = context.Branch.Id,
                ProductId = product.Id,
                QuantityMilli = 0,
                AverageCostMicroPaisa = 0,
                ReorderLevelMilli = request.ReorderLevelMilli,
                UpdatedAtUtc = now,
                RowVersion = 1
            };
            _db.StockBalances.Add(balance);

            if (request.OpeningQuantityMilli > 0 && adjustmentNumber is not null)
            {
                var adjustment = new StockAdjustment
                {
                    StoreId = context.Store.Id,
                    BranchId = context.Branch.Id,
                    DocumentNumber = adjustmentNumber,
                    AdjustmentType = AdjustmentType.Opening,
                    AdjustmentDateUtc = now,
                    Reason = "Opening stock",
                    Status = AdjustmentStatus.Posted,
                    PostedAtUtc = now,
                    PostedByUserId = context.Operator.Id,
                    Notes = "Created with product",
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id,
                    RowVersion = 1
                };
                _db.StockAdjustments.Add(adjustment);

                ProductBatch? openingBatch = null;
                if (product.IsBatchTracked)
                {
                    openingBatch = await BatchSupport.GetOrCreateForReceiptAsync(
                        _db,
                        context.Branch.Id,
                        product,
                        request.OpeningBatchNumber,
                        request.OpeningManufacturingDate,
                        request.OpeningExpiryDate,
                        now,
                        context.Operator.Id,
                        cancellationToken);
                    BatchSupport.Receive(openingBatch, request.OpeningQuantityMilli, now, context.Operator.Id);
                }

                var item = new StockAdjustmentItem
                {
                    StockAdjustmentId = adjustment.Id,
                    ProductId = product.Id,
                    ProductBatchId = openingBatch?.Id,
                    QuantityMilli = request.OpeningQuantityMilli,
                    UnitCostMicroPaisa = checked(request.OpeningUnitCostPaisa * WeightedAverageCost.MicroPaisaPerPaisa),
                    TotalCostPaisa = openingTotalCost,
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id,
                    RowVersion = 1
                };
                _db.StockAdjustmentItems.Add(item);

                balance.AverageCostMicroPaisa = WeightedAverageCost.ApplyReceipt(0, 0, request.OpeningQuantityMilli, openingTotalCost);
                balance.QuantityMilli = request.OpeningQuantityMilli;

                _db.StockMovements.Add(new StockMovement
                {
                    StoreId = context.Store.Id,
                    BranchId = context.Branch.Id,
                    ProductId = product.Id,
                    ProductBatchId = openingBatch?.Id,
                    MovementType = StockMovementType.Opening,
                    QuantityInMilli = request.OpeningQuantityMilli,
                    QuantityOutMilli = 0,
                    UnitCostMicroPaisa = item.UnitCostMicroPaisa,
                    TotalCostPaisa = openingTotalCost,
                    BalanceAfterMilli = request.OpeningQuantityMilli,
                    SourceDocumentType = DocumentType.StockAdjustment,
                    SourceDocumentId = adjustment.Id,
                    SourceDocumentNumber = adjustmentNumber,
                    SourceLineId = item.Id,
                    OccurredAtUtc = now,
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id
                });

                if (openingTotalCost > 0 && journalNumber is not null)
                {
                    PostingSupport.AddJournal(
                        _db,
                        context,
                        periodId,
                        journalNumber,
                        DocumentType.StockAdjustment,
                        adjustment.Id,
                        adjustmentNumber,
                        $"Opening stock - {product.Sku}",
                        [
                            new JournalDraftLine(
                                PostingSupport.RequireAccount(accounts, AccountCodes.Inventory),
                                openingTotalCost,
                                0,
                                Description: "Opening inventory"),
                            new JournalDraftLine(
                                PostingSupport.RequireAccount(accounts, AccountCodes.OpeningBalanceEquity),
                                0,
                                openingTotalCost,
                                Description: "Opening balance equity")
                        ]);
                }
            }

            PostingSupport.AddAudit(_db, context, "product.create", nameof(Product), product.Id, $"{sku} - {name}");
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new SaveProductResultDto(product.Id, product.Sku, product.Name, true);
        }
        else
        {
            var product = await _db.Products.FirstOrDefaultAsync(
                item => item.Id == request.Id.Value && item.StoreId == context.Store.Id && !item.IsDeleted,
                cancellationToken) ?? throw AppException.NotFound("Product was not found.");

            if (product.BaseUnitId != request.BaseUnitId)
            {
                throw AppException.Validation("base_unit_locked", "The base unit cannot be changed after a product is created.");
            }

            product.Sku = sku;
            product.Name = name;
            product.CategoryId = request.CategoryId;
            product.BrandId = request.BrandId;
            product.TaxRateBasisPoints = request.TaxRateBasisPoints;
            product.IsActive = request.IsActive;
            if (product.IsBatchTracked != request.IsBatchTracked || product.IsExpiryTracked != request.IsExpiryTracked)
            {
                var hasBatchHistory = await _db.ProductBatches.AnyAsync(item => item.ProductId == product.Id, cancellationToken)
                    || await _db.StockMovements.AnyAsync(item => item.ProductId == product.Id, cancellationToken);
                if (hasBatchHistory)
                {
                    throw AppException.Validation("tracking_change_blocked", "Batch or expiry tracking cannot be changed after stock activity exists for the product.");
                }

                product.IsBatchTracked = request.IsBatchTracked;
                product.IsExpiryTracked = request.IsExpiryTracked;
            }

            product.UpdatedAtUtc = now;
            product.UpdatedByUserId = context.Operator.Id;

            var balance = await _db.StockBalances.FirstOrDefaultAsync(
                item => item.BranchId == context.Branch.Id && item.ProductId == product.Id,
                cancellationToken);
            if (balance is null)
            {
                _db.StockBalances.Add(new StockBalance
                {
                    BranchId = context.Branch.Id,
                    ProductId = product.Id,
                    ReorderLevelMilli = request.ReorderLevelMilli,
                    UpdatedAtUtc = now,
                    RowVersion = 1
                });
            }
            else
            {
                balance.ReorderLevelMilli = request.ReorderLevelMilli;
                balance.UpdatedAtUtc = now;
            }

            var productUnit = await _db.ProductUnits
                .Where(item => item.ProductId == product.Id && item.IsBaseUnit)
                .OrderByDescending(item => item.IsActive)
                .FirstOrDefaultAsync(cancellationToken);
            if (productUnit is null)
            {
                productUnit = new ProductUnit
                {
                    ProductId = product.Id,
                    UnitId = product.BaseUnitId,
                    ConversionNumerator = 1,
                    ConversionDenominator = 1,
                    IsBaseUnit = true,
                    IsDefaultSaleUnit = true,
                    IsDefaultPurchaseUnit = true,
                    IsActive = true,
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id,
                    RowVersion = 1
                };
                _db.ProductUnits.Add(productUnit);
            }

            var prices = await _db.ProductPrices
                .Where(item => item.ProductUnitId == productUnit.Id && item.PriceType == PriceType.Retail)
                .OrderByDescending(item => item.EffectiveFromUtc)
                .ToListAsync(cancellationToken);
            var currentPrice = prices.FirstOrDefault(item => item.IsActive);
            if (currentPrice is null || currentPrice.AmountPaisa != request.SalePricePaisa)
            {
                var latestFrom = prices.Count == 0 ? DateTimeOffset.MinValue : prices.Max(item => item.EffectiveFromUtc);
                var newFrom = now > latestFrom ? now : latestFrom.AddTicks(1);
                foreach (var price in prices.Where(item => item.IsActive))
                {
                    price.IsActive = false;
                    price.EffectiveToUtc = newFrom;
                    price.UpdatedAtUtc = now;
                    price.UpdatedByUserId = context.Operator.Id;
                }

                _db.ProductPrices.Add(new ProductPrice
                {
                    ProductId = product.Id,
                    ProductUnitId = productUnit.Id,
                    PriceType = PriceType.Retail,
                    AmountPaisa = request.SalePricePaisa,
                    EffectiveFromUtc = newFrom,
                    IsActive = true,
                    CreatedAtUtc = now,
                    CreatedByUserId = context.Operator.Id,
                    RowVersion = 1
                });
            }

            PostingSupport.AddAudit(_db, context, "product.update", nameof(Product), product.Id, $"{sku} - {name}");
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new SaveProductResultDto(product.Id, product.Sku, product.Name, false);
        }
    }

    public async Task<IReadOnlyList<ProductUnitAdminDto>> GetProductUnitsAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var product = await _db.Products.FirstOrDefaultAsync(item => item.Id == productId && item.StoreId == context.Store.Id && !item.IsDeleted, cancellationToken)
            ?? throw AppException.NotFound("Product was not found.");
        var asOf = DateTimeOffset.UtcNow;
        var units = await (from productUnit in _db.ProductUnits
                           join unit in _db.Units on productUnit.UnitId equals unit.Id
                           where productUnit.ProductId == product.Id
                           orderby productUnit.IsBaseUnit descending, unit.Name
                           select new { ProductUnit = productUnit, Unit = unit })
            .ToListAsync(cancellationToken);
        var unitIds = units.Select(item => item.ProductUnit.Id).ToArray();
        var prices = await _db.ProductPrices.Where(price => unitIds.Contains(price.ProductUnitId) && price.PriceType == PriceType.Retail
                && price.IsActive && price.EffectiveFromUtc <= asOf && (price.EffectiveToUtc == null || price.EffectiveToUtc > asOf))
            .OrderByDescending(price => price.EffectiveFromUtc).ToListAsync(cancellationToken);
        var barcodes = await _db.ProductBarcodes.Where(barcode => unitIds.Contains(barcode.ProductUnitId) && barcode.IsActive)
            .ToListAsync(cancellationToken);
        var primaryBarcodes = barcodes.GroupBy(barcode => barcode.ProductUnitId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(item => item.IsPrimary).First());
        return units.Select(item =>
        {
            var price = prices.FirstOrDefault(value => value.ProductUnitId == item.ProductUnit.Id)?.AmountPaisa ?? 0;
            var barcode = primaryBarcodes.GetValueOrDefault(item.ProductUnit.Id);
            return new ProductUnitAdminDto(item.ProductUnit.Id, item.Unit.Id, item.Unit.Name, item.Unit.Symbol,
                item.ProductUnit.ConversionNumerator, item.ProductUnit.ConversionDenominator,
                item.ProductUnit.IsDefaultSaleUnit, item.ProductUnit.IsDefaultPurchaseUnit, price,
                barcode?.Barcode, barcode?.BarcodeType.ToString());
        }).ToArray();
    }

    public async Task<ProductBarcodeLookupDto> FindProductByBarcodeAsync(string barcode, CancellationToken cancellationToken = default)
    {
        var value = (barcode ?? string.Empty).Trim();
        if (value.Length is < 1 or > 64) throw AppException.Validation("barcode_invalid", "Enter a valid barcode.");
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var match = await (from code in _db.ProductBarcodes
                           join unit in _db.ProductUnits on code.ProductUnitId equals unit.Id
                           join product in _db.Products on unit.ProductId equals product.Id
                           where code.Barcode == value && code.IsActive && unit.IsActive
                               && product.StoreId == context.Store.Id && !product.IsDeleted && product.IsActive
                           select new { Product = product, ProductUnit = unit }).FirstOrDefaultAsync(cancellationToken)
            ?? throw AppException.NotFound("No active product matches this barcode.");
        var productDto = (await GetProductsAsync(cancellationToken)).FirstOrDefault(item => item.Id == match.Product.Id)
            ?? throw AppException.NotFound("Product was not found.");
        var units = await GetProductUnitsAsync(match.Product.Id, cancellationToken);
        var unitDto = units.First(item => item.Id == match.ProductUnit.Id);
        return new ProductBarcodeLookupDto(productDto, unitDto);
    }

    public async Task<ProductUnitAdminDto> SaveProductUnitAsync(Guid productId, SaveProductUnitRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var barcodeText = request.Barcode?.Trim();
        if (request.ConversionNumerator <= 0 || request.ConversionDenominator <= 0 || request.SalePricePaisa < 0)
            throw AppException.Validation("product_unit_invalid", "Conversion values must be positive and price cannot be negative.");
        if (barcodeText?.Length > 64)
            throw AppException.Validation("barcode_invalid", "Barcode cannot exceed 64 characters.");
        if (barcodeText is not null && (string.IsNullOrWhiteSpace(request.BarcodeType) || !Enum.TryParse<BarcodeType>(request.BarcodeType, true, out _)))
            throw AppException.Validation("barcode_type_invalid", "Select a supported barcode type.");

        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var product = await _db.Products.FirstOrDefaultAsync(item => item.Id == productId && item.StoreId == context.Store.Id && !item.IsDeleted, cancellationToken)
            ?? throw AppException.NotFound("Product was not found.");
        var baseUnit = await _db.Units.FirstAsync(item => item.Id == product.BaseUnitId, cancellationToken);
        var unit = await _db.Units.FirstOrDefaultAsync(item => item.Id == request.UnitId && item.IsActive, cancellationToken)
            ?? throw AppException.Validation("unit_invalid", "Select an active unit.");
        if (unit.Dimension != baseUnit.Dimension)
            throw AppException.Validation("unit_dimension_mismatch", "Product units must use the same measurement dimension as the base unit.");
        if (unit.Id == product.BaseUnitId && (request.ConversionNumerator != 1 || request.ConversionDenominator != 1))
            throw AppException.Validation("base_unit_conversion_invalid", "The base unit conversion must be 1:1.");

        var productUnit = request.Id is { } unitId
            ? await _db.ProductUnits.FirstOrDefaultAsync(item => item.Id == unitId && item.ProductId == product.Id, cancellationToken)
            : await _db.ProductUnits.FirstOrDefaultAsync(item => item.ProductId == product.Id && item.UnitId == unit.Id, cancellationToken);
        if (request.Id is not null && productUnit is null) throw AppException.NotFound("Product unit was not found.");
        if (productUnit is not null && productUnit.UnitId != unit.Id)
            throw AppException.Validation("product_unit_identity_locked", "An existing product unit cannot be changed to a different unit.");

        var now = DateTimeOffset.UtcNow;
        var isNew = productUnit is null;
        productUnit ??= new ProductUnit { ProductId = product.Id, UnitId = unit.Id, CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1 };

        if (request.IsDefaultSaleUnit)
            await _db.ProductUnits.Where(item => item.ProductId == product.Id && item.Id != productUnit.Id && item.IsDefaultSaleUnit)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsDefaultSaleUnit, false), cancellationToken);
        if (request.IsDefaultPurchaseUnit)
            await _db.ProductUnits.Where(item => item.ProductId == product.Id && item.Id != productUnit.Id && item.IsDefaultPurchaseUnit)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsDefaultPurchaseUnit, false), cancellationToken);

        productUnit.ConversionNumerator = request.ConversionNumerator;
        productUnit.ConversionDenominator = request.ConversionDenominator;
        productUnit.IsBaseUnit = unit.Id == product.BaseUnitId;
        productUnit.IsDefaultSaleUnit = request.IsDefaultSaleUnit;
        productUnit.IsDefaultPurchaseUnit = request.IsDefaultPurchaseUnit;
        productUnit.IsActive = true;
        productUnit.UpdatedAtUtc = now;
        productUnit.UpdatedByUserId = context.Operator.Id;
        if (isNew) _db.ProductUnits.Add(productUnit);

        if (barcodeText is not null)
        {
            var duplicate = await _db.ProductBarcodes.AnyAsync(item => item.Barcode == barcodeText && item.ProductUnitId != productUnit.Id, cancellationToken);
            if (duplicate) throw AppException.Conflict("barcode_duplicate", "That barcode is already assigned to another product unit.");
            var barcode = await _db.ProductBarcodes.FirstOrDefaultAsync(item => item.ProductUnitId == productUnit.Id && item.IsPrimary, cancellationToken);
            barcode ??= await _db.ProductBarcodes.FirstOrDefaultAsync(item => item.ProductUnitId == productUnit.Id, cancellationToken);
            barcode ??= new ProductBarcode { ProductId = product.Id, ProductUnitId = productUnit.Id, CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1 };
            barcode.Barcode = barcodeText;
            barcode.BarcodeType = Enum.Parse<BarcodeType>(request.BarcodeType!, true);
            barcode.IsPrimary = true;
            barcode.IsActive = true;
            barcode.UpdatedAtUtc = now;
            barcode.UpdatedByUserId = context.Operator.Id;
            if (_db.Entry(barcode).State == EntityState.Detached) _db.ProductBarcodes.Add(barcode);
        }

        var prices = await _db.ProductPrices.Where(item => item.ProductUnitId == productUnit.Id && item.PriceType == PriceType.Retail)
            .OrderByDescending(item => item.EffectiveFromUtc).ToListAsync(cancellationToken);
        if (prices.FirstOrDefault(item => item.IsActive)?.AmountPaisa != request.SalePricePaisa)
        {
            var latest = prices.Count == 0 ? DateTimeOffset.MinValue : prices.Max(item => item.EffectiveFromUtc);
            var effective = now > latest ? now : latest.AddTicks(1);
            foreach (var oldPrice in prices.Where(item => item.IsActive))
            {
                oldPrice.IsActive = false; oldPrice.EffectiveToUtc = effective; oldPrice.UpdatedAtUtc = now; oldPrice.UpdatedByUserId = context.Operator.Id;
            }
            _db.ProductPrices.Add(new ProductPrice { ProductId = product.Id, ProductUnitId = productUnit.Id, PriceType = PriceType.Retail,
                AmountPaisa = request.SalePricePaisa, EffectiveFromUtc = effective, IsActive = true,
                CreatedAtUtc = now, CreatedByUserId = context.Operator.Id, RowVersion = 1 });
        }

        PostingSupport.AddAudit(_db, context, "product.unit_saved", nameof(ProductUnit), productUnit.Id, $"{product.Sku} / {unit.Name}");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ProductUnitAdminDto(productUnit.Id, unit.Id, unit.Name, unit.Symbol, productUnit.ConversionNumerator,
            productUnit.ConversionDenominator, productUnit.IsDefaultSaleUnit, productUnit.IsDefaultPurchaseUnit,
            request.SalePricePaisa, barcodeText, barcodeText is null ? null : request.BarcodeType);
    }

    public async Task<IReadOnlyList<ProductBarcodeDto>> GetProductBarcodesAsync(Guid productId, Guid productUnitId, CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var productExists = await _db.Products.AnyAsync(item => item.Id == productId && item.StoreId == context.Store.Id && !item.IsDeleted, cancellationToken);
        var valid = productExists && await _db.ProductUnits.AnyAsync(unit => unit.Id == productUnitId && unit.ProductId == productId, cancellationToken);
        if (!valid) throw AppException.NotFound("Product unit was not found.");
        return await _db.ProductBarcodes.Where(item => item.ProductUnitId == productUnitId)
            .OrderByDescending(item => item.IsPrimary).ThenBy(item => item.Barcode)
            .Select(item => new ProductBarcodeDto(item.Id, item.ProductUnitId, item.Barcode, item.BarcodeType.ToString(), item.IsPrimary, item.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<ProductBarcodeDto> SaveProductBarcodeAsync(Guid productId, SaveProductBarcodeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var value = request.Barcode.Trim();
        if (value.Length is < 1 or > 64 || !Enum.TryParse<BarcodeType>(request.BarcodeType, true, out var barcodeType))
            throw AppException.Validation("barcode_invalid", "Enter a barcode of at most 64 characters and select a supported barcode type.");
        await using var transaction = await _db.BeginImmediateAsync(cancellationToken);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var product = await _db.Products.FirstOrDefaultAsync(item => item.Id == productId && item.StoreId == context.Store.Id && !item.IsDeleted, cancellationToken)
            ?? throw AppException.NotFound("Product was not found.");
        var unit = await _db.ProductUnits.FirstOrDefaultAsync(item => item.Id == request.ProductUnitId && item.ProductId == productId, cancellationToken)
            ?? throw AppException.NotFound("Product unit was not found.");
        var duplicate = await _db.ProductBarcodes.AnyAsync(item => item.Barcode == value && item.Id != request.Id, cancellationToken);
        if (duplicate) throw AppException.Conflict("barcode_duplicate", "That barcode is already assigned to another product unit.");
        var entity = request.Id is { } barcodeId
            ? await _db.ProductBarcodes.FirstOrDefaultAsync(item => item.Id == barcodeId && item.ProductUnitId == unit.Id, cancellationToken)
            : null;
        if (request.Id is not null && entity is null) throw AppException.NotFound("Barcode was not found for this product unit.");
        var isNew = entity is null;
        entity ??= new ProductBarcode { ProductId = productId, ProductUnitId = unit.Id, CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedByUserId = context.Operator.Id, RowVersion = 1 };
        if (request.IsPrimary)
            await _db.ProductBarcodes.Where(item => item.ProductUnitId == unit.Id && item.Id != entity.Id && item.IsPrimary)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsPrimary, false), cancellationToken);
        entity.Barcode = value; entity.BarcodeType = barcodeType; entity.IsPrimary = request.IsPrimary; entity.IsActive = request.IsActive;
        entity.UpdatedAtUtc = DateTimeOffset.UtcNow; entity.UpdatedByUserId = context.Operator.Id;
        if (isNew) _db.ProductBarcodes.Add(entity);
        PostingSupport.AddAudit(_db, context, "product.barcode_saved", nameof(ProductBarcode), entity.Id, $"{product.Sku}: {value}");
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ProductBarcodeDto(entity.Id, entity.ProductUnitId, entity.Barcode, entity.BarcodeType.ToString(), entity.IsPrimary, entity.IsActive);
    }
}
