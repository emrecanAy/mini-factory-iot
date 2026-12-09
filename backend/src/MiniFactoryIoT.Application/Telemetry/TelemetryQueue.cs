using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace MiniFactoryIoT.Application.Telemetry;

/// <summary>
/// The hand-over point between "a message arrived" and "a message is processed". A telemetry
/// source only writes here and returns at once, so a slow database never blocks the MQTT client's
/// callback. The queue is bounded: when it is full, writers wait instead of memory growing without
/// limit, and with QoS 1 the broker keeps the rest until we catch up.
/// </summary>
public sealed class TelemetryQueue
{
    private readonly Channel<IncomingTelemetry> _channel;

    public TelemetryQueue(IOptions<TelemetryOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _channel = Channel.CreateBounded<IncomingTelemetry>(new BoundedChannelOptions(options.Value.QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
        });
    }

    public int Count => _channel.Reader.Count;

    public ValueTask EnqueueAsync(IncomingTelemetry telemetry, CancellationToken cancellationToken) =>
        _channel.Writer.WriteAsync(telemetry, cancellationToken);

    public IAsyncEnumerable<IncomingTelemetry> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
