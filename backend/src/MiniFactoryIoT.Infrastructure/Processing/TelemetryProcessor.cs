using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MiniFactoryIoT.Application.Telemetry;
using Npgsql;

namespace MiniFactoryIoT.Infrastructure.Processing;

/// <summary>
/// The single reader of the <see cref="TelemetryQueue"/>. Messages are processed one at a time, in
/// arrival order, so two readings of the same machine never update its state concurrently.
/// </summary>
internal sealed class TelemetryProcessor(
    TelemetryQueue queue, IServiceScopeFactory scopes, ILogger<TelemetryProcessor> logger) : BackgroundService
{
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var incoming in queue.ReadAllAsync(stoppingToken))
        {
            await ProcessWithRetryAsync(incoming, stoppingToken);
        }
    }

    /// <summary>
    /// If PostgreSQL is down the message is retried with a growing pause rather than lost. While
    /// we wait, the queue fills up, the MQTT reader slows down and the broker holds the rest.
    /// </summary>
    private async Task ProcessWithRetryAsync(IncomingTelemetry incoming, CancellationToken stoppingToken)
    {
        var delay = TimeSpan.FromSeconds(1);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetRequiredService<ProcessTelemetry>();
                await handler.HandleAsync(incoming, stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (IsTransient(ex))
            {
                logger.LogError(
                    "Database unavailable while storing {MessageId} ({Error}); retrying in {Delay}s",
                    incoming.Message.MessageId, ex.Message, delay.TotalSeconds);
                await Task.Delay(delay, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxRetryDelay.Ticks));
            }
#pragma warning disable CA1031 // A message that fails for a non-transient reason is logged and skipped.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                logger.LogError(ex, "Dropped telemetry {MessageId} after an unexpected error", incoming.Message.MessageId);
                return;
            }
        }
    }

    internal static bool IsTransient(Exception exception)
    {
        for (var ex = exception; ex is not null; ex = ex.InnerException)
        {
            if (ex is NpgsqlException { IsTransient: true } or TimeoutException or SocketException)
            {
                return true;
            }
        }

        return false;
    }
}
