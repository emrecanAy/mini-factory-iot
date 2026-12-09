namespace MiniFactoryIoT.Domain;

/// <param name="WarningCelsius">At or above: Warning.</param>
/// <param name="CriticalCelsius">At or above: Critical.</param>
/// <param name="ClearMarginCelsius">
/// An alarm closes only after the temperature has fallen this far below its limit (hysteresis).
/// Without it a reading that wobbles around 85 °C would open and close an alarm on every message.
/// </param>
public sealed record AlarmThresholds(double WarningCelsius = 85, double CriticalCelsius = 95, double ClearMarginCelsius = 2)
{
    public double LimitFor(AlarmSeverity severity) =>
        severity == AlarmSeverity.Critical ? CriticalCelsius : WarningCelsius;
}

/// <param name="Raise">The severity to open an alarm for, or <c>null</c> if none is needed.</param>
/// <param name="Resolve">Open alarms that the current temperature clears.</param>
public sealed record AlarmDecision(AlarmSeverity? Raise, IReadOnlyList<MachineAlarm> Resolve);

/// <summary>
/// Turns a temperature into alarm changes. Pure logic: easy to test, and the same whether the
/// reading came from the simulator or a real PLC.
/// </summary>
public static class AlarmRules
{
    public static AlarmSeverity? Classify(double temperatureCelsius, AlarmThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        if (temperatureCelsius >= thresholds.CriticalCelsius)
        {
            return AlarmSeverity.Critical;
        }

        return temperatureCelsius >= thresholds.WarningCelsius ? AlarmSeverity.Warning : null;
    }

    /// <summary>
    /// At most one open alarm per severity: while a Warning is open, further hot readings do not
    /// raise another one. Each open alarm closes on its own once the temperature drops below its
    /// limit minus the clear margin.
    /// </summary>
    public static AlarmDecision Evaluate(
        double temperatureCelsius, IReadOnlyCollection<MachineAlarm> openAlarms, AlarmThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(openAlarms);
        ArgumentNullException.ThrowIfNull(thresholds);

        var resolve = openAlarms
            .Where(alarm => temperatureCelsius < thresholds.LimitFor(alarm.Severity) - thresholds.ClearMarginCelsius)
            .ToList();

        var level = Classify(temperatureCelsius, thresholds);
        var raise = level is { } severity && !openAlarms.Any(alarm => alarm.Severity == severity) ? level : null;

        return new AlarmDecision(raise, resolve);
    }
}
