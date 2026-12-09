using Microsoft.Extensions.Diagnostics.HealthChecks;
using MiniFactoryIoT.Application.Abstractions;
using MiniFactoryIoT.Infrastructure.Persistence;

namespace MiniFactoryIoT.Infrastructure;

internal sealed class DatabaseHealthCheck(FactoryDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy("PostgreSQL is reachable.")
            : HealthCheckResult.Unhealthy("PostgreSQL is not reachable.");
}

/// <summary>Degraded, not unhealthy: the API still serves history while the broker is away.</summary>
internal sealed class TelemetrySourceHealthCheck(IEnumerable<ITelemetrySource> sources) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var disconnected = sources.Where(s => !s.IsConnected).Select(s => s.Name).ToList();
        return Task.FromResult(disconnected.Count == 0
            ? HealthCheckResult.Healthy("Connected to every telemetry source.")
            : HealthCheckResult.Degraded($"Not connected: {string.Join(", ", disconnected)}."));
    }
}
