using System.Net;
using System.Text;
using System.Text.Json;
using KiryanaPOS.Desktop.Services;

namespace KiryanaPOS.UnitTests;

public sealed class ApiClientTests
{
    private const string BackupJson = """
        {
          "id": "018f0000-0000-7000-8000-000000000001",
          "backupType": "Manual",
          "fileName": "test.db",
          "relativePath": "backups/test.db",
          "sizeBytes": 123,
          "sha256": "abc",
          "status": "Verified",
          "startedAtUtc": "2026-12-31T00:00:00Z",
          "completedAtUtc": "2026-12-31T00:00:01Z",
          "error": null,
          "isEncrypted": false
        }
        """;

    [Fact]
    public async Task Transport_retry_reuses_idempotency_key_and_new_command_uses_new_key()
    {
        var handler = new RecordingHandler((attempt, _) =>
        {
            if (attempt == 1)
            {
                throw new HttpRequestException("temporary transport failure");
            }

            return Task.FromResult(JsonResponse(BackupJson));
        });
        var client = new ApiClient("http://127.0.0.1:5187", handler, TimeSpan.FromMilliseconds(1));

        var first = await client.CreateBackupAsync();
        var second = await client.CreateBackupAsync();

        Assert.Equal("test.db", first.FileName);
        Assert.Equal("test.db", second.FileName);
        Assert.Equal(3, handler.Requests.Count);
        Assert.All(handler.Requests, request => Assert.Equal("POST", request.Method));
        Assert.All(handler.Requests, request => Assert.False(string.IsNullOrWhiteSpace(request.IdempotencyKey)));
        Assert.Equal(handler.Requests[0].IdempotencyKey, handler.Requests[1].IdempotencyKey);
        Assert.Equal(handler.Requests[0].Body, handler.Requests[1].Body);
        Assert.NotEqual(handler.Requests[0].IdempotencyKey, handler.Requests[2].IdempotencyKey);
    }

    [Fact]
    public async Task Timeout_retries_three_times_with_same_key_then_maps_to_api_timeout()
    {
        var handler = new RecordingHandler((_, _) => throw new TaskCanceledException("simulated timeout"));
        var client = new ApiClient("http://127.0.0.1:5187", handler, TimeSpan.FromMilliseconds(1));

        var error = await Assert.ThrowsAsync<PosApiException>(() => client.CreateBackupAsync());

        Assert.Equal("api_timeout", error.Code);
        Assert.Equal(0, error.StatusCode);
        Assert.Equal(3, handler.Requests.Count);
        Assert.Single(handler.Requests.Select(request => request.IdempotencyKey).Distinct());
    }

    [Fact]
    public async Task Unreachable_retries_boundedly_and_maps_to_api_unreachable()
    {
        var handler = new RecordingHandler((_, _) => throw new HttpRequestException("connection refused"));
        var client = new ApiClient("http://127.0.0.1:5187", handler, TimeSpan.FromMilliseconds(1));

        var error = await Assert.ThrowsAsync<PosApiException>(() => client.CreateBackupAsync());

        Assert.Equal("api_unreachable", error.Code);
        Assert.Equal(3, handler.Requests.Count);
        Assert.Single(handler.Requests.Select(request => request.IdempotencyKey).Distinct());
    }

    [Fact]
    public async Task Read_request_does_not_send_idempotency_key()
    {
        var handler = new RecordingHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"storeName\":\"Test\",\"defaultLanguageCode\":\"en\",\"receiptHeader\":\"\",\"receiptFooter\":\"\"}", Encoding.UTF8, "application/json")
        }));
        var client = new ApiClient("http://127.0.0.1:5187", handler, TimeSpan.FromMilliseconds(1));

        await client.GetStoreSettingsAsync();

        var request = Assert.Single(handler.Requests);
        Assert.Equal("GET", request.Method);
        Assert.Null(request.IdempotencyKey);
    }

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private sealed class RecordingHandler(Func<int, HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            var key = request.Headers.TryGetValues("Idempotency-Key", out var values) ? values.Single() : null;
            Requests.Add(new RecordedRequest(request.Method.Method, request.RequestUri?.PathAndQuery ?? string.Empty, body, key));
            return await responder(Requests.Count, request);
        }
    }

    private sealed record RecordedRequest(string Method, string Path, string? Body, string? IdempotencyKey);
}
