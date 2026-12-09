namespace MiniFactoryIoT.Domain;

/// <summary>
/// A machine on the shop floor and the latest state it reported. The state is a convenience copy of
/// the newest telemetry record, so the dashboard does not have to search the history for it.
/// </summary>
public sealed class Machine
{
    public Machine(string id, string name, string location, DateTimeOffset createdAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id;
        Name = name;
        Location = location;
        IsActive = true;
        CreatedAtUtc = createdAtUtc;
    }

    /// <summary>Business identifier sent by the device, e.g. <c>CONVEYOR-001</c>.</summary>
    public string Id { get; private set; }

    public string Name { get; private set; }

    public string Location { get; private set; }

    /// <summary>Telemetry for an inactive machine is refused.</summary>
    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public double? TemperatureCelsius { get; private set; }

    public bool? IsRunning { get; private set; }

    public long? TotalProduced { get; private set; }

    /// <summary>When the device says it took the newest measurement.</summary>
    public DateTimeOffset? LastDeviceTimestampUtc { get; private set; }

    /// <summary>When the server received the newest measurement. Used for online/offline.</summary>
    public DateTimeOffset? LastReceivedAtUtc { get; private set; }

    /// <summary>
    /// Takes over the values of a record if it is the newest one seen. Networks and brokers can
    /// deliver messages late or out of order; an older measurement must not overwrite a newer state.
    /// </summary>
    /// <returns><c>true</c> when the record became the machine's current state.</returns>
    public bool ApplyTelemetry(TelemetryRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (record.MachineId != Id)
        {
            throw new InvalidOperationException($"Telemetry for {record.MachineId} cannot update {Id}.");
        }

        if (LastDeviceTimestampUtc is { } newest && record.DeviceTimestampUtc < newest)
        {
            return false;
        }

        TemperatureCelsius = record.TemperatureCelsius;
        IsRunning = record.IsRunning;
        TotalProduced = record.TotalProduced;
        LastDeviceTimestampUtc = record.DeviceTimestampUtc;
        LastReceivedAtUtc = record.ReceivedAtUtc;
        return true;
    }

    /// <summary>
    /// A guess based on the last message's arrival, not a real link check: a machine that is
    /// switched off and one whose network cable is unplugged look the same from here.
    /// </summary>
    public ConnectionStatus GetConnectionStatus(DateTimeOffset nowUtc, TimeSpan offlineAfter) =>
        LastReceivedAtUtc is { } seen && nowUtc - seen <= offlineAfter
            ? ConnectionStatus.Online
            : ConnectionStatus.Offline;
}

public enum ConnectionStatus
{
    Offline,
    Online,
}
