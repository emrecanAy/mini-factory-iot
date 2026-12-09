namespace MiniFactoryIoT.Application.Telemetry;

/// <summary>
/// One measurement in the shape the application understands, whatever transport brought it. The
/// MQTT adapter maps its JSON payload to this; an OPC UA or Modbus adapter would do the same.
/// </summary>
public sealed record TelemetryMessage(
    string MessageId,
    string MachineId,
    DateTimeOffset TimestampUtc,
    double TemperatureCelsius,
    bool IsRunning,
    long TotalProduced,
    string Source);

/// <param name="ReceivedAtUtc">Server time when the message arrived; kept apart from the device's clock.</param>
/// <param name="Origin">Where it came from, for logs, e.g. the MQTT topic.</param>
public sealed record IncomingTelemetry(TelemetryMessage Message, DateTimeOffset ReceivedAtUtc, string Origin);
