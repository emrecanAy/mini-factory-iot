using Microsoft.Extensions.Options;
using MiniFactoryIoT.Application.Telemetry;

namespace MiniFactoryIoT.UnitTests;

public sealed class TelemetryValidatorTests
{
    private readonly TelemetryValidator _validator = new(Options.Create(new TelemetryOptions()));

    [Fact]
    public void A_valid_message_is_accepted() =>
        Assert.Empty(_validator.Validate(Telemetry.Valid(), Telemetry.Now));

    [Theory]
    [InlineData(-20.1)]
    [InlineData(250.1)]
    [InlineData(double.NaN)]
    public void A_temperature_outside_the_demo_range_is_rejected(double temperature)
    {
        var errors = _validator.Validate(Telemetry.Valid(temperature: temperature), Telemetry.Now);

        Assert.Contains(errors, e => e.Contains("temperatureCelsius", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(-20)]
    [InlineData(250)]
    public void The_limits_themselves_are_accepted(double temperature) =>
        Assert.Empty(_validator.Validate(Telemetry.Valid(temperature: temperature), Telemetry.Now));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_machine_id_is_rejected(string machineId)
    {
        var errors = _validator.Validate(Telemetry.Valid() with { MachineId = machineId }, Telemetry.Now);

        Assert.Contains("machineId is required.", errors);
    }

    [Fact]
    public void An_empty_message_id_is_rejected() =>
        Assert.Contains("messageId is required.", _validator.Validate(Telemetry.Valid(messageId: " "), Telemetry.Now));

    [Fact]
    public void A_negative_production_count_is_rejected() =>
        Assert.Contains("totalProduced cannot be negative.", _validator.Validate(Telemetry.Valid(produced: -1), Telemetry.Now));

    [Fact]
    public void A_timestamp_with_a_local_offset_is_rejected()
    {
        var istanbul = new DateTimeOffset(2026, 12, 9, 13, 30, 0, TimeSpan.FromHours(3));

        var errors = _validator.Validate(Telemetry.Valid(timestamp: istanbul), Telemetry.Now);

        Assert.Contains("timestampUtc must be in UTC (end with Z).", errors);
    }

    [Fact]
    public void A_timestamp_far_in_the_future_points_at_a_broken_device_clock()
    {
        var errors = _validator.Validate(Telemetry.Valid(timestamp: Telemetry.Now.AddHours(1)), Telemetry.Now);

        Assert.Contains("timestampUtc is in the future; check the device clock.", errors);
    }
}
