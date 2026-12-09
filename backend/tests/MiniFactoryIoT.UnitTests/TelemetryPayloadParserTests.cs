using System.Text;
using MiniFactoryIoT.Infrastructure.Mqtt;

namespace MiniFactoryIoT.UnitTests;

public sealed class TelemetryPayloadParserTests
{
    private const string Topic = "factory/line-1/conveyor-001/telemetry";

    private const string ValidJson = """
        {"messageId":"demo-001","machineId":"CONVEYOR-001","timestampUtc":"2026-12-09T10:30:00Z",
         "temperatureCelsius":78.4,"isRunning":true,"totalProduced":1250,"source":"manual-test"}
        """;

    [Fact]
    public void The_contract_payload_is_mapped_to_a_message()
    {
        var result = TelemetryPayloadParser.Parse(Topic, Encoding.UTF8.GetBytes(ValidJson));

        var message = Assert.IsType<MiniFactoryIoT.Application.Telemetry.TelemetryMessage>(result.Message);
        Assert.Equal("demo-001", message.MessageId);
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 10, 30, 0, TimeSpan.Zero), message.TimestampUtc);
        Assert.Equal(78.4, message.TemperatureCelsius);
        Assert.Equal(1250, message.TotalProduced);
        Assert.Equal("manual-test", message.Source);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("[]")]
    [InlineData("")]
    [InlineData("null")]
    public void Broken_payloads_are_reported_not_thrown(string payload)
    {
        var result = TelemetryPayloadParser.Parse(Topic, Encoding.UTF8.GetBytes(payload));

        Assert.Null(result.Message);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void Missing_fields_are_listed()
    {
        var result = TelemetryPayloadParser.Parse(Topic, Encoding.UTF8.GetBytes("""{"messageId":"x","machineId":"CONVEYOR-001"}"""));

        Assert.Contains("timestampUtc", result.Error, StringComparison.Ordinal);
        Assert.Contains("totalProduced", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void A_timestamp_without_a_zone_is_refused()
    {
        var json = ValidJson.Replace("10:30:00Z", "10:30:00", StringComparison.Ordinal);

        Assert.Null(TelemetryPayloadParser.Parse(Topic, Encoding.UTF8.GetBytes(json)).Message);
    }

    [Fact]
    public void A_device_cannot_publish_in_another_machines_name()
    {
        var result = TelemetryPayloadParser.Parse("factory/line-1/press-007/telemetry", Encoding.UTF8.GetBytes(ValidJson));

        Assert.Null(result.Message);
        Assert.Contains("does not belong", result.Error, StringComparison.Ordinal);
    }
}
