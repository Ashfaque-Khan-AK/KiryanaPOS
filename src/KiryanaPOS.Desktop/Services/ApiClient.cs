using System.Net.Http.Json;
using System.Text.Json;
using KiryanaPOS.Contracts.Cash;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Purchasing;
using KiryanaPOS.Contracts.Reports;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.Contracts.Setup;

namespace KiryanaPOS.Desktop.Services;

/// <summary>
/// Thin HTTP gateway to the local host API. The desktop never opens SQLite directly; every
/// durable read and write goes through the API so single-PC and future LAN modes share one path.
/// </summary>
public sealed class ApiClient
{
    public const string DefaultBaseUrl = "http://127.0.0.1:5187";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;

    public ApiClient(string? baseUrl = null)
    {
        var configured = baseUrl
            ?? Environment.GetEnvironmentVariable("KIRYANA_API_URL")
            ?? DefaultBaseUrl;
        _http = new HttpClient
        {
            BaseAddress = new Uri(configured.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    public string BaseAddress => _http.BaseAddress?.ToString() ?? DefaultBaseUrl;

    public Task<BootstrapDto> GetBootstrapAsync(CancellationToken cancellationToken = default) =>
        SendAsync<BootstrapDto>(HttpMethod.Get, "api/bootstrap", null, cancellationToken);

    public Task<IReadOnlyList<ProductDto>> GetProductsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<ProductDto>>(HttpMethod.Get, "api/products", null, cancellationToken);

    public Task<SaveProductResultDto> SaveProductAsync(SaveProductRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<SaveProductResultDto>(HttpMethod.Post, "api/products", request, cancellationToken);

    public Task<IReadOnlyList<CustomerDto>> GetCustomersAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<CustomerDto>>(HttpMethod.Get, "api/customers", null, cancellationToken);

    public Task<CustomerDto> SaveCustomerAsync(SavePartyRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CustomerDto>(HttpMethod.Post, "api/customers", request, cancellationToken);

    public Task<PartyPaymentResultDto> ReceiveCustomerPaymentAsync(Guid customerId, PartyPaymentRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PartyPaymentResultDto>(HttpMethod.Post, $"api/customers/{customerId}/payments", request, cancellationToken);

    public Task<IReadOnlyList<SupplierDto>> GetSuppliersAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<SupplierDto>>(HttpMethod.Get, "api/suppliers", null, cancellationToken);

    public Task<SupplierDto> SaveSupplierAsync(SavePartyRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<SupplierDto>(HttpMethod.Post, "api/suppliers", request, cancellationToken);

    public Task<PartyPaymentResultDto> PaySupplierAsync(Guid supplierId, PartyPaymentRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PartyPaymentResultDto>(HttpMethod.Post, $"api/suppliers/{supplierId}/payments", request, cancellationToken);

    public Task<IReadOnlyList<SaleListItemDto>> GetSalesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<SaleListItemDto>>(HttpMethod.Get, "api/sales", null, cancellationToken);

    public Task<SaleDetailDto> GetSaleAsync(Guid saleId, CancellationToken cancellationToken = default) =>
        SendAsync<SaleDetailDto>(HttpMethod.Get, $"api/sales/{saleId}", null, cancellationToken);

    public Task<SaleDetailDto> CreateSaleAsync(CreateSaleRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<SaleDetailDto>(HttpMethod.Post, "api/sales", request, cancellationToken);

    public Task<SaleReturnResultDto> CreateSaleReturnAsync(Guid saleId, CreateSaleReturnRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<SaleReturnResultDto>(HttpMethod.Post, $"api/sales/{saleId}/returns", request, cancellationToken);

    public Task<IReadOnlyList<PurchaseListItemDto>> GetPurchasesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<PurchaseListItemDto>>(HttpMethod.Get, "api/purchases", null, cancellationToken);

    public Task<PurchaseDetailDto> GetPurchaseAsync(Guid purchaseId, CancellationToken cancellationToken = default) =>
        SendAsync<PurchaseDetailDto>(HttpMethod.Get, $"api/purchases/{purchaseId}", null, cancellationToken);

    public Task<PurchaseDetailDto> CreatePurchaseAsync(CreatePurchaseRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<PurchaseDetailDto>(HttpMethod.Post, "api/purchases", request, cancellationToken);

    public Task<CashStatusDto> GetCashStatusAsync(CancellationToken cancellationToken = default) =>
        SendAsync<CashStatusDto>(HttpMethod.Get, "api/cash/status", null, cancellationToken);

    public Task<CashStatusDto> OpenCashSessionAsync(OpenCashSessionRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CashStatusDto>(HttpMethod.Post, "api/cash/open", request, cancellationToken);

    public Task<CashStatusDto> CloseCashSessionAsync(CloseCashSessionRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CashStatusDto>(HttpMethod.Post, "api/cash/close", request, cancellationToken);

    public Task<ExpenseDto> CreateExpenseAsync(CreateExpenseRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<ExpenseDto>(HttpMethod.Post, "api/expenses", request, cancellationToken);

    public Task<DashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default) =>
        SendAsync<DashboardDto>(HttpMethod.Get, "api/reports/dashboard", null, cancellationToken);

    public Task<ReportOverviewDto> GetReportAsync(DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default) =>
        SendAsync<ReportOverviewDto>(
            HttpMethod.Get,
            $"api/reports/overview?from={fromDate:yyyy-MM-dd}&to={toDate:yyyy-MM-dd}",
            null,
            cancellationToken);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: JsonOptions);
        }

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new PosApiException("api_timeout", 0, "The local API did not respond in time.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new PosApiException("api_unreachable", 0, exception.Message, exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw await BuildExceptionAsync(response, cancellationToken);
            }

            try
            {
                var result = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
                return result ?? throw new PosApiException("invalid_response", (int)response.StatusCode, "The API returned an empty response.");
            }
            catch (JsonException exception)
            {
                throw new PosApiException("invalid_response", (int)response.StatusCode, exception.Message, exception);
            }
        }
    }

    private static async Task<PosApiException> BuildExceptionAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var statusCode = (int)response.StatusCode;
        string? code = null;
        string? detail = null;
        try
        {
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(text))
            {
                using var document = JsonDocument.Parse(text);
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    if (document.RootElement.TryGetProperty("code", out var codeElement) && codeElement.ValueKind == JsonValueKind.String)
                    {
                        code = codeElement.GetString();
                    }

                    if (document.RootElement.TryGetProperty("detail", out var detailElement) && detailElement.ValueKind == JsonValueKind.String)
                    {
                        detail = detailElement.GetString();
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Non-JSON error bodies still map to a generic HTTP error code.
        }

        code ??= statusCode switch
        {
            400 => "invalid_request",
            404 => "not_found",
            409 => "conflict",
            >= 500 => "server_error",
            _ => "http_error"
        };
        detail ??= response.ReasonPhrase;
        return new PosApiException(code, statusCode, detail);
    }
}
