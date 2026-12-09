using Microsoft.Extensions.Options;

namespace MiniFactoryIoT.Application.Telemetry;

/// <summary>Checks a message against the MQTT contract before anything is stored.</summary>
public sealed class TelemetryValidator(IOptions<TelemetryOptions> options)
{
    public const int MaxIdLength = 100;

    public IReadOnlyList<string> Validate(TelemetryMessage message, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(message);
        var settings = options.Value;
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(message.MessageId))
        {
            errors.Add("messageId is required.");
        }
        else if (message.MessageId.Length > MaxIdLength)
        {
            errors.Add($"messageId must be at most {MaxIdLength} characters.");
        }

        if (string.IsNullOrWhiteSpace(message.MachineId))
        {
            errors.Add("machineId is required.");
        }
        else if (message.MachineId.Length > MaxIdLength)
        {
            errors.Add($"machineId must be at most {MaxIdLength} characters.");
        }

        if (double.IsNaN(message.TemperatureCelsius)
            || message.TemperatureCelsius < settings.MinTemperatureCelsius
            || message.TemperatureCelsius > settings.MaxTemperatureCelsius)
        {
            errors.Add(
                $"temperatureCelsius must be between {settings.MinTemperatureCelsius} and {settings.MaxTemperatureCelsius}.");
        }

        if (message.TotalProduced < 0)
        {
            errors.Add("totalProduced cannot be negative.");
        }

        if (message.TimestampUtc.Offset != TimeSpan.Zero)
        {
            errors.Add("timestampUtc must be in UTC (end with Z).");
        }
        else if (message.TimestampUtc > nowUtc.AddSeconds(settings.MaxClockSkewSeconds))
        {
            errors.Add("timestampUtc is in the future; check the device clock.");
        }

        return errors;
    }
}
