using System.ComponentModel.DataAnnotations;

namespace MiniFactoryIoT.Infrastructure.Mqtt;

public sealed class MqttOptions
{
    public const string Section = "Mqtt";

    [Required]
    public string Host { get; set; } = "localhost";

    [Range(1, 65535)]
    public int Port { get; set; } = 1883;

    /// <summary>
    /// Must stay the same between restarts: the broker keeps this client's session (subscription and
    /// undelivered QoS 1 messages) under this id while the API is down.
    /// </summary>
    [Required]
    public string ClientId { get; set; } = "mini-factory-api";

    /// <summary><c>+</c> matches one topic level: every machine on every line.</summary>
    [Required]
    public string TopicFilter { get; set; } = "factory/+/+/telemetry";

    /// <summary>How long the broker keeps our session after we disconnect.</summary>
    [Range(0, 86_400)]
    public int SessionExpirySeconds { get; set; } = 3600;

    [Range(1, 300)]
    public int MaxReconnectDelaySeconds { get; set; } = 30;

    public string? Username { get; set; }

    public string? Password { get; set; }
}
