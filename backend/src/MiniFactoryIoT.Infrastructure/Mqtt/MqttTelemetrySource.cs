using System.Buffers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniFactoryIoT.Application.Abstractions;
using MiniFactoryIoT.Application.Telemetry;
using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;

namespace MiniFactoryIoT.Infrastructure.Mqtt;

/// <summary>
/// Subscribes to the telemetry topics and hands every message to the <see cref="TelemetryQueue"/>.
/// It keeps reconnecting with a growing pause when the broker is away, and it never lets a bad
/// message take the subscription down.
/// </summary>
internal sealed class MqttTelemetrySource(
    IOptions<MqttOptions> options,
    TelemetryQueue queue,
    TimeProvider time,
    ILogger<MqttTelemetrySource> logger) : ITelemetrySource, IAsyncDisposable
{
    private readonly IMqttClient _client = new MqttClientFactory().CreateMqttClient();

    public string Name => "mqtt";

    public bool IsConnected => _client.IsConnected;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        _client.ApplicationMessageReceivedAsync += args => OnMessageAsync(args, cancellationToken);
        _client.DisconnectedAsync += args =>
        {
            if (args.ClientWasConnected && !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("Lost the MQTT broker connection ({Reason}); reconnecting", args.Reason);
            }

            return Task.CompletedTask;
        };

        var delay = TimeSpan.FromSeconds(1);
        var maxDelay = TimeSpan.FromSeconds(settings.MaxReconnectDelaySeconds);
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    if (!_client.IsConnected)
                    {
                        await ConnectAndSubscribeAsync(settings, cancellationToken);
                        delay = TimeSpan.FromSeconds(1);
                    }

                    await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
#pragma warning disable CA1031 // Any connection failure is logged and retried.
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    logger.LogWarning(
                        "MQTT broker {Host}:{Port} is not reachable ({Error}); next try in {Delay}s",
                        settings.Host, settings.Port, ex.Message, delay.TotalSeconds);
                    await Task.Delay(delay, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, maxDelay.Ticks));
                }
            }
        }
        finally
        {
            await DisconnectAsync();
        }
    }

    private async Task ConnectAndSubscribeAsync(MqttOptions settings, CancellationToken cancellationToken)
    {
        var builder = new MqttClientOptionsBuilder()
            .WithTcpServer(settings.Host, settings.Port)
            .WithClientId(settings.ClientId)
            .WithProtocolVersion(MqttProtocolVersion.V500)
            // A persistent session: while the API is down the broker keeps QoS 1 messages for us.
            .WithCleanStart(false)
            .WithSessionExpiryInterval((uint)settings.SessionExpirySeconds)
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(15))
            .WithTimeout(TimeSpan.FromSeconds(5));
        if (!string.IsNullOrEmpty(settings.Username))
        {
            builder = builder.WithCredentials(settings.Username, settings.Password);
        }

        var result = await _client.ConnectAsync(builder.Build(), cancellationToken);
        logger.LogInformation(
            "Connected to MQTT broker {Host}:{Port} (session resumed: {SessionPresent})",
            settings.Host, settings.Port, result.IsSessionPresent);

        var subscribe = new MqttClientSubscribeOptionsBuilder()
            .WithTopicFilter(filter => filter
                .WithTopic(settings.TopicFilter)
                // QoS 1, "at least once": the broker resends until we acknowledge. Duplicates are
                // possible, which is why every message carries a messageId.
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce))
            .Build();
        await _client.SubscribeAsync(subscribe, cancellationToken);
        logger.LogInformation("Subscribed to {TopicFilter}", settings.TopicFilter);
    }

    private async Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs args, CancellationToken cancellationToken)
    {
        var receivedAt = time.GetUtcNow();
        var topic = args.ApplicationMessage.Topic;
        try
        {
            var parsed = TelemetryPayloadParser.Parse(topic, args.ApplicationMessage.Payload.ToArray());
            if (parsed.Message is null)
            {
                // A broken message is logged and dropped. Throwing here would only make the broker
                // resend the same broken bytes forever.
                logger.LogWarning("Skipped a message on {Topic}: {Error}", topic, parsed.Error);
                return;
            }

            logger.LogDebug("Received {MessageId} on {Topic}", parsed.Message.MessageId, topic);

            // Only a hand-over: the database work happens in TelemetryProcessor. If the queue is
            // full this waits, which slows the broker down instead of growing memory.
            await queue.EnqueueAsync(new IncomingTelemetry(parsed.Message, receivedAt, $"mqtt:{topic}"), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutting down.
        }
#pragma warning disable CA1031 // A single message must never break the subscription.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            logger.LogError(ex, "Failed to handle a message on {Topic}", topic);
        }
    }

    private async Task DisconnectAsync()
    {
        if (!_client.IsConnected)
        {
            return;
        }

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await _client.DisconnectAsync(new MqttClientDisconnectOptionsBuilder().Build(), timeout.Token);
            logger.LogInformation("Disconnected from the MQTT broker");
        }
#pragma warning disable CA1031 // Best effort on shutdown.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            logger.LogDebug(ex, "MQTT disconnect on shutdown failed");
        }
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
