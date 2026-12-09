using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MiniFactoryIoT.Application.Abstractions;

namespace MiniFactoryIoT.Infrastructure.Processing;

/// <summary>Runs every registered telemetry source for the lifetime of the app.</summary>
internal sealed class TelemetrySourceHost(IEnumerable<ITelemetrySource> sources, ILogger<TelemetrySourceHost> logger)
    : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var running = sources.Select(source =>
        {
            logger.LogInformation("Starting telemetry source {Source}", source.Name);
            return source.StartAsync(stoppingToken);
        });
        return Task.WhenAll(running);
    }
}
