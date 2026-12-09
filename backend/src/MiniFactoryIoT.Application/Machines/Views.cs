using MiniFactoryIoT.Domain;

namespace MiniFactoryIoT.Application.Machines;

/// <param name="LastSeenUtc">Device time of the newest measurement.</param>
/// <param name="LastReceivedUtc">Server time when the newest measurement arrived.</param>
public sealed record MachineView(
    string MachineId,
    string Name,
    string Location,
    bool? IsRunning,
    double? TemperatureCelsius,
    long? TotalProduced,
    DateTimeOffset? LastSeenUtc,
    DateTimeOffset? LastReceivedUtc,
    string ConnectionStatus,
    int OpenAlarmCount)
{
    public static MachineView From(Machine machine, int openAlarmCount, DateTimeOffset nowUtc, TimeSpan offlineAfter)
    {
        ArgumentNullException.ThrowIfNull(machine);
        return new MachineView(
            machine.Id,
            machine.Name,
            machine.Location,
            machine.IsRunning,
            machine.TemperatureCelsius,
            machine.TotalProduced,
            machine.LastDeviceTimestampUtc,
            machine.LastReceivedAtUtc,
            machine.GetConnectionStatus(nowUtc, offlineAfter).ToString(),
            openAlarmCount);
    }
}

public sealed record TelemetryView(
    string MessageId,
    string MachineId,
    DateTimeOffset DeviceTimestampUtc,
    DateTimeOffset ReceivedAtUtc,
    double TemperatureCelsius,
    bool IsRunning,
    long TotalProduced,
    string Source)
{
    public static TelemetryView From(TelemetryRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new TelemetryView(
            record.MessageId,
            record.MachineId,
            record.DeviceTimestampUtc,
            record.ReceivedAtUtc,
            record.TemperatureCelsius,
            record.IsRunning,
            record.TotalProduced,
            record.Source);
    }
}

public sealed record AlarmView(
    long Id,
    string MachineId,
    string Severity,
    string Status,
    string Message,
    double TemperatureCelsius,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ResolvedAtUtc)
{
    public static AlarmView From(MachineAlarm alarm)
    {
        ArgumentNullException.ThrowIfNull(alarm);
        return new AlarmView(
            alarm.Id,
            alarm.MachineId,
            alarm.Severity.ToString(),
            alarm.Status.ToString(),
            alarm.Message,
            alarm.TemperatureCelsius,
            alarm.CreatedAtUtc,
            alarm.ResolvedAtUtc);
    }
}

/// <summary>Sent to the dashboard after a message became the machine's current state.</summary>
public sealed record TelemetryUpdate(MachineView Machine, TelemetryView Telemetry);
