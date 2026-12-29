namespace KiryanaPOS.Contracts.Health;

/// <summary>Shared response returned by the API liveness and readiness endpoints.</summary>
public sealed record HealthResponse(string Status, string Service, DateTimeOffset CheckedAtUtc);
