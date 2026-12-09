using System.ComponentModel.DataAnnotations;

namespace MiniFactoryIoT.Application.Telemetry;

public sealed class TelemetryOptions
{
    public const string Section = "Telemetry";

    /// <summary>Demo validation range. A real sensor's datasheet gives the real one.</summary>
    public double MinTemperatureCelsius { get; set; } = -20;

    public double MaxTemperatureCelsius { get; set; } = 250;

    /// <summary>How far in the future a device timestamp may be before it is treated as a broken clock.</summary>
    [Range(0, 3600)]
    public int MaxClockSkewSeconds { get; set; } = 300;

    /// <summary>A machine with no message for this long is shown as offline.</summary>
    [Range(1, 3600)]
    public int OfflineAfterSeconds { get; set; } = 10;

    /// <summary>How many received messages may wait for the database before the MQTT reader slows down.</summary>
    [Range(1, 100_000)]
    public int QueueCapacity { get; set; } = 1000;

    public double WarningCelsius { get; set; } = 85;

    public double CriticalCelsius { get; set; } = 95;

    public double ClearMarginCelsius { get; set; } = 2;
}
