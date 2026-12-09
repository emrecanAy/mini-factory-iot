namespace MiniFactoryIoT.Domain;

public sealed class MachineAlarm
{
    private MachineAlarm(
        string machineId, AlarmSeverity severity, string message, double temperatureCelsius, DateTimeOffset createdAtUtc)
    {
        MachineId = machineId;
        Severity = severity;
        Message = message;
        TemperatureCelsius = temperatureCelsius;
        CreatedAtUtc = createdAtUtc;
        Status = AlarmStatus.Open;
    }

    public long Id { get; private set; }

    public string MachineId { get; private set; }

    public AlarmSeverity Severity { get; private set; }

    public string Message { get; private set; }

    /// <summary>The temperature that raised the alarm.</summary>
    public double TemperatureCelsius { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? ResolvedAtUtc { get; private set; }

    public AlarmStatus Status { get; private set; }

    public static MachineAlarm Raise(
        string machineId, AlarmSeverity severity, double temperatureCelsius, double thresholdCelsius, DateTimeOffset nowUtc)
    {
        var label = severity == AlarmSeverity.Critical ? "Critical" : "Warning";
        var message = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{label}: motor temperature {temperatureCelsius:0.0} °C reached the {thresholdCelsius:0.#} °C limit.");
        return new MachineAlarm(machineId, severity, message, temperatureCelsius, nowUtc);
    }

    public void Resolve(DateTimeOffset nowUtc)
    {
        if (Status == AlarmStatus.Resolved)
        {
            return;
        }

        Status = AlarmStatus.Resolved;
        ResolvedAtUtc = nowUtc;
    }
}

public enum AlarmSeverity
{
    Warning = 1,
    Critical = 2,
}

public enum AlarmStatus
{
    Open,
    Resolved,
}
