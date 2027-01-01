using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;
using KiryanaPOS.IntegrationTests.Infrastructure;

namespace KiryanaPOS.IntegrationTests;

public sealed class ReportTests
{
    [Fact]
    public async Task Stock_and_slow_moving_reports_exclude_recently_sold_products_and_value_remaining_stock()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Report Customer", null, null, 1_000_000, true)));
        var soldProduct = await CreateProductAsync(host, bootstrap, "REPORT-SOLD", 10_000, 10_000, 10_000);
        var idleProduct = await CreateProductAsync(host, bootstrap, "REPORT-IDLE", 20_000, 5_000, 20_000);

        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            customer.Id,
            [new SaleLineRequest(soldProduct.Id, null, 1_000, null, 0)],
            0,
            [],
            null)));
        Assert.Equal(10_000, sale.GrandTotalPaisa);

        var stock = await host.ReportsAsync(service => service.GetStockReportAsync());
        var soldRow = stock.Items.Single(item => item.ProductId == soldProduct.Id);
        var idleRow = stock.Items.Single(item => item.ProductId == idleProduct.Id);
        Assert.Equal(9_000, soldRow.QuantityMilli);
        Assert.Equal(90_000, soldRow.InventoryValuePaisa);
        Assert.Equal(5_000, idleRow.QuantityMilli);
        Assert.Equal(100_000, idleRow.InventoryValuePaisa);
        Assert.Equal(190_000, stock.TotalValuePaisa);

        var slow = await host.ReportsAsync(service => service.GetSlowMovingStockReportAsync(90));
        Assert.Equal(90, slow.Days);
        Assert.Equal(1, slow.ItemCount);
        Assert.Equal(100_000, slow.TotalValuePaisa);
        var item = Assert.Single(slow.Items);
        Assert.Equal(idleProduct.Id, item.ProductId);
        Assert.Equal(5_000, item.QuantityMilli);
        Assert.Null(item.LastSoldAtUtc);
        Assert.Null(item.DaysSinceLastSale);
    }

    private static async Task<SaveProductResultDto> CreateProductAsync(
        PosTestHost host,
        BootstrapDto bootstrap,
        string sku,
        long salePricePaisa,
        long openingQuantityMilli,
        long openingUnitCostPaisa)
    {
        var unit = bootstrap.Units.First();
        return await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            null,
            sku,
            "Product " + sku,
            bootstrap.Categories.FirstOrDefault()?.Id,
            unit.Id,
            salePricePaisa,
            0,
            0,
            true,
            openingQuantityMilli,
            openingUnitCostPaisa)));
    }
}
