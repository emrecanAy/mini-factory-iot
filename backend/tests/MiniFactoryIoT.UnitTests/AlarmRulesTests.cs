using MiniFactoryIoT.Domain;

namespace MiniFactoryIoT.UnitTests;

public sealed class AlarmRulesTests
{
    private static readonly AlarmThresholds Thresholds = new();

    [Theory]
    [InlineData(84.9, null)]
    [InlineData(85.0, AlarmSeverity.Warning)]
    [InlineData(94.9, AlarmSeverity.Warning)]
    [InlineData(95.0, AlarmSeverity.Critical)]
    [InlineData(120.0, AlarmSeverity.Critical)]
    public void Temperatures_are_classified_at_85_and_95_degrees(double temperature, AlarmSeverity? expected) =>
        Assert.Equal(expected, AlarmRules.Classify(temperature, Thresholds));

    [Fact]
    public void A_hot_reading_without_an_open_alarm_raises_one()
    {
        var decision = AlarmRules.Evaluate(88, [], Thresholds);

        Assert.Equal(AlarmSeverity.Warning, decision.Raise);
        Assert.Empty(decision.Resolve);
    }

    [Fact]
    public void While_a_warning_is_open_another_hot_reading_raises_nothing()
    {
        var open = Open(AlarmSeverity.Warning);

        var decision = AlarmRules.Evaluate(89, [open], Thresholds);

        Assert.Null(decision.Raise);
        Assert.Empty(decision.Resolve);
    }

    [Fact]
    public void Getting_hotter_adds_a_critical_alarm_next_to_the_open_warning()
    {
        var decision = AlarmRules.Evaluate(97, [Open(AlarmSeverity.Warning)], Thresholds);

        Assert.Equal(AlarmSeverity.Critical, decision.Raise);
        Assert.Empty(decision.Resolve);
    }

    [Fact]
    public void An_alarm_stays_open_until_the_temperature_is_below_the_limit_minus_the_margin()
    {
        var warning = Open(AlarmSeverity.Warning);

        Assert.Empty(AlarmRules.Evaluate(83.5, [warning], Thresholds).Resolve);
        Assert.Equal([warning], AlarmRules.Evaluate(82.9, [warning], Thresholds).Resolve);
    }

    [Fact]
    public void Cooling_from_critical_to_warning_closes_the_critical_and_raises_a_warning()
    {
        var critical = Open(AlarmSeverity.Critical);

        var decision = AlarmRules.Evaluate(90, [critical], Thresholds);

        Assert.Equal([critical], decision.Resolve);
        Assert.Equal(AlarmSeverity.Warning, decision.Raise);
    }

    private static MachineAlarm Open(AlarmSeverity severity) =>
        MachineAlarm.Raise("CONVEYOR-001", severity, 90, Thresholds.LimitFor(severity), Telemetry.Now);
}
