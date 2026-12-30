using System.Globalization;
using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Sales;

namespace KiryanaPOS.Api;

public static class PosApiEndpoints
{
    public static IEndpointRouteBuilder MapPosApi(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api");

        api.MapGet("/bootstrap", async (ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.GetBootstrapAsync(ct)))
            .WithTags("Setup")
            .WithName("GetBootstrap");

        MapProducts(api);
        MapParties(api);
        MapSales(api);
        MapPurchases(api);
        MapCash(api);
        MapReports(api);

        return endpoints;
    }

    private static void MapProducts(IEndpointRouteBuilder api)
    {
        api.MapGet("/products", async (ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.GetProductsAsync(ct)))
            .WithTags("Catalog")
            .WithName("GetProducts");

        api.MapPost("/products", async (SaveProductRequest request, ICatalogService service, CancellationToken ct) =>
                Results.Ok(await service.SaveProductAsync(request, ct)))
            .WithTags("Catalog")
            .WithName("SaveProduct");
    }

    private static void MapParties(IEndpointRouteBuilder api)
    {
        api.MapGet("/customers", async (IPartyService service, CancellationToken ct) =>
                Results.Ok(await service.GetCustomersAsync(ct)))
            .WithTags("Parties")
            .WithName("GetCustomers");

        api.MapPost("/customers", async (SavePartyRequest request, IPartyService service, CancellationToken ct) =>
                Results.Ok(await service.SaveCustomerAsync(request, ct)))
            .WithTags("Parties")
            .WithName("SaveCustomer");

        api.MapPost("/customers/{id:guid}/payments", async (Guid id, PartyPaymentRequest request, IPartyService service, CancellationToken ct) =>
                Results.Ok(await service.ReceiveCustomerPaymentAsync(request with { PartyId = id }, ct)))
            .WithTags("Parties")
            .WithName("ReceiveCustomerPayment");

        api.MapGet("/suppliers", async (IPartyService service, CancellationToken ct) =>
                Results.Ok(await service.GetSuppliersAsync(ct)))
            .WithTags("Parties")
            .WithName("GetSuppliers");

        api.MapPost("/suppliers", async (SavePartyRequest request, IPartyService service, CancellationToken ct) =>
                Results.Ok(await service.SaveSupplierAsync(request, ct)))
            .WithTags("Parties")
            .WithName("SaveSupplier");

        api.MapPost("/suppliers/{id:guid}/payments", async (Guid id, PartyPaymentRequest request, IPartyService service, CancellationToken ct) =>
                Results.Ok(await service.PaySupplierAsync(request with { PartyId = id }, ct)))
            .WithTags("Parties")
            .WithName("PaySupplier");
    }

    private static void MapSales(IEndpointRouteBuilder api)
    {
        api.MapGet("/sales", async (ISalesService service, CancellationToken ct) =>
                Results.Ok(await service.GetSalesAsync(ct)))
            .WithTags("Sales")
            .WithName("GetSales");

        api.MapGet("/sales/{id:guid}", async (Guid id, ISalesService service, CancellationToken ct) =>
                Results.Ok(await service.GetSaleAsync(id, ct)))
            .WithTags("Sales")
            .WithName("GetSale");

        api.MapPost("/sales", async (CreateSaleRequest request, ISalesService service, CancellationToken ct) =>
            {
                var sale = await service.CreateSaleAsync(request, ct);
                return Results.Created($"/api/sales/{sale.Id}", sale);
            })
            .WithTags("Sales")
            .WithName("CreateSale");

        api.MapPost("/sales/{id:guid}/returns", async (Guid id, CreateSaleReturnRequest request, ISalesService service, CancellationToken ct) =>
            {
                var result = await service.CreateSaleReturnAsync(request with { SaleId = id }, ct);
                return Results.Created($"/api/sales/{id}", result);
            })
            .WithTags("Sales")
            .WithName("CreateSaleReturn");
    }

    private static void MapPurchases(IEndpointRouteBuilder api)
    {
        api.MapGet("/purchases", async (IPurchasingService service, CancellationToken ct) =>
                Results.Ok(await service.GetPurchasesAsync(ct)))
            .WithTags("Purchases")
            .WithName("GetPurchases");

        api.MapGet("/purchases/{id:guid}", async (Guid id, IPurchasingService service, CancellationToken ct) =>
                Results.Ok(await service.GetPurchaseAsync(id, ct)))
            .WithTags("Purchases")
            .WithName("GetPurchase");

        api.MapPost("/purchases", async (CreatePurchaseRequest request, IPurchasingService service, CancellationToken ct) =>
            {
                var purchase = await service.CreatePurchaseAsync(request, ct);
                return Results.Created($"/api/purchases/{purchase.Id}", purchase);
            })
            .WithTags("Purchases")
            .WithName("CreatePurchase");
    }

    private static void MapCash(IEndpointRouteBuilder api)
    {
        api.MapGet("/cash/status", async (ICashService service, CancellationToken ct) =>
                Results.Ok(await service.GetCashStatusAsync(ct)))
            .WithTags("Cash")
            .WithName("GetCashStatus");

        api.MapPost("/cash/open", async (OpenCashSessionRequest request, ICashService service, CancellationToken ct) =>
                Results.Ok(await service.OpenSessionAsync(request, ct)))
            .WithTags("Cash")
            .WithName("OpenCashSession");

        api.MapPost("/cash/close", async (CloseCashSessionRequest request, ICashService service, CancellationToken ct) =>
                Results.Ok(await service.CloseSessionAsync(request, ct)))
            .WithTags("Cash")
            .WithName("CloseCashSession");

        api.MapPost("/expenses", async (CreateExpenseRequest request, ICashService service, CancellationToken ct) =>
            {
                var expense = await service.CreateExpenseAsync(request, ct);
                return Results.Created($"/api/expenses/{expense.Id}", expense);
            })
            .WithTags("Cash")
            .WithName("CreateExpense");
    }

    private static void MapReports(IEndpointRouteBuilder api)
    {
        api.MapGet("/reports/dashboard", async (IReportService service, CancellationToken ct) =>
                Results.Ok(await service.GetDashboardAsync(ct)))
            .WithTags("Reports")
            .WithName("GetDashboard");

        api.MapGet("/reports/overview", async (string? from, string? to, IReportService service, CancellationToken ct) =>
            {
                if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fromDate)
                    || !DateOnly.TryParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var toDate))
                {
                    throw AppException.Validation("date_invalid", "Use dates in yyyy-MM-dd format.");
                }

                return Results.Ok(await service.GetReportAsync(fromDate, toDate, ct));
            })
            .WithTags("Reports")
            .WithName("GetReportOverview");
    }
}
