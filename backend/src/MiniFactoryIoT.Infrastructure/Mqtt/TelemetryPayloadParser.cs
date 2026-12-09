using System.Globalization;
using System.Text.Json;
using MiniFactoryIoT.Application.Telemetry;

namespace MiniFactoryIoT.Infrastructure.Mqtt;

/// <summary>
/// Turns the MQTT JSON payload into a <see cref="TelemetryMessage"/>. This is the only place that
/// knows the wire format; a Modbus or OPC UA adapter would have its own mapper to the same type.
/// </summary>
internal static class TelemetryPayloadParser
{
    public const int MaxPayloadBytes = 16 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static ParseResult Parse(string topic, ReadOnlySpan<byte> payload)
    {
        if (payload.Length == 0)
        {
            return ParseResult.Fail("The payload is empty.");
        }

        if (payload.Length > MaxPayloadBytes)
        {
            return ParseResult.Fail($"The payload is larger than {MaxPayloadBytes} bytes.");
        }

        TelemetryPayload? body;
        try
        {
            body = JsonSerializer.Deserialize<TelemetryPayload>(payload, JsonOptions);
        }
        catch (JsonException ex)
        {
            return ParseResult.Fail($"The payload is not valid JSON: {ex.Message}");
        }

        if (body is null)
        {
            return ParseResult.Fail("The payload is empty JSON.");
        }

        var missing = new List<string>();
        if (body.MessageId is null) missing.Add("messageId");
        if (body.MachineId is null) missing.Add("machineId");
        if (body.TimestampUtc is null) missing.Add("timestampUtc");
        if (body.TemperatureCelsius is null) missing.Add("temperatureCelsius");
        if (body.IsRunning is null) missing.Add("isRunning");
        if (body.TotalProduced is null) missing.Add("totalProduced");
        if (missing.Count > 0)
        {
            return ParseResult.Fail($"Missing fields: {string.Join(", ", missing)}.");
        }

        if (!TryParseTimestamp(body.TimestampUtc!, out var timestamp))
        {
            return ParseResult.Fail("timestampUtc must be an ISO 8601 time with a zone, e.g. 2026-12-09T10:30:00Z.");
        }

        // factory/{line}/{device}/telemetry: the device in the topic must be the machine in the payload,
        // otherwise one device could publish values in another machine's name.
        var segments = topic.Split('/');
        if (segments.Length != 4 || !string.Equals(segments[2], body.MachineId, StringComparison.OrdinalIgnoreCase))
        {
            return ParseResult.Fail($"Topic '{topic}' does not belong to machine '{body.MachineId}'.");
        }

        return ParseResult.Ok(new TelemetryMessage(
            body.MessageId!,
            body.MachineId!,
            timestamp,
            body.TemperatureCelsius!.Value,
            body.IsRunning!.Value,
            body.TotalProduced!.Value,
            string.IsNullOrWhiteSpace(body.Source) ? "unknown" : body.Source));
    }

    /// <summary>Requires an explicit zone: "10:30" alone would mean whatever the server's local time is.</summary>
    private static bool TryParseTimestamp(string text, out DateTimeOffset value)
    {
        value = default;
        var hasZone = text.EndsWith('Z') || text.EndsWith('z')
            || (text.Length > 6 && (text[^6] == '+' || text[^6] == '-') && text[^3] == ':');
        return hasZone && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }

    private sealed record TelemetryPayload(
        string? MessageId,
        string? MachineId,
        string? TimestampUtc,
        double? TemperatureCelsius,
        bool? IsRunning,
        long? TotalProduced,
        string? Source);
}

internal sealed record ParseResult(TelemetryMessage? Message, string? Error)
{
    public static ParseResult Ok(TelemetryMessage message) => new(message, null);

    public static ParseResult Fail(string error) => new(null, error);
}
