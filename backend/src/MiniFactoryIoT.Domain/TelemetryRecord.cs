namespace MiniFactoryIoT.Domain;

/// <summary>One measurement as it arrived. Records are never changed after they are stored.</summary>
public sealed class TelemetryRecord
{
    public TelemetryRecord(
        string messageId,
        string machineId,
        DateTimeOffset deviceTimestampUtc,
        DateTimeOffset receivedAtUtc,
        double temperatureCelsius,
        bool isRunning,
        long totalProduced,
        string source)
    {
        MessageId = messageId;
        MachineId = machineId;
        DeviceTimestampUtc = deviceTimestampUtc;
        ReceivedAtUtc = receivedAtUtc;
        TemperatureCelsius = temperatureCelsius;
        IsRunning = isRunning;
        TotalProduced = totalProduced;
        Source = source;
    }

    public long Id { get; private set; }

    /// <summary>Unique per message; a second delivery of the same message is recognised by it.</summary>
    public string MessageId { get; private set; }

    public string MachineId { get; private set; }

    /// <summary>Measurement time according to the device (or the gateway that stamped it).</summary>
    public DateTimeOffset DeviceTimestampUtc { get; private set; }

    /// <summary>Arrival time according to the server. Kept apart because device clocks drift.</summary>
    public DateTimeOffset ReceivedAtUtc { get; private set; }

    public double TemperatureCelsius { get; private set; }

    public bool IsRunning { get; private set; }

    public long TotalProduced { get; private set; }

    /// <summary>Who produced the message: <c>simulator</c>, <c>manual-test</c>, later a gateway name.</summary>
    public string Source { get; private set; }
}
