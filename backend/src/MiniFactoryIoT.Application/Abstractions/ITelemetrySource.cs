namespace MiniFactoryIoT.Application.Abstractions;

/// <summary>
/// Anything that delivers machine telemetry: today an MQTT subscription, later perhaps an OPC UA
/// or Modbus TCP reader. A source converts its protocol's data into a
/// <see cref="Telemetry.TelemetryMessage"/> and writes it to the <see cref="Telemetry.TelemetryQueue"/>.
/// The rest of the application never learns which protocol was used.
/// </summary>
public interface ITelemetrySource
{
    /// <summary>A short name for logs and the health check, e.g. <c>mqtt</c>.</summary>
    string Name { get; }

    /// <summary>Whether the source currently has a working connection to its devices or broker.</summary>
    bool IsConnected { get; }

    /// <summary>Runs until <paramref name="cancellationToken"/> is cancelled, reconnecting on its own.</summary>
    Task StartAsync(CancellationToken cancellationToken);
}
