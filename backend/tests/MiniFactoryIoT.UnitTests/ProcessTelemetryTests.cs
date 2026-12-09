using MiniFactoryIoT.Application.Telemetry;
using MiniFactoryIoT.Domain;

namespace MiniFactoryIoT.UnitTests;

public sealed class ProcessTelemetryTests
{
    private readonly UseCase _useCase = new();

    [Fact]
    public async Task A_valid_message_is_stored_and_becomes_the_machines_state()
    {
        var result = await _useCase.SendAsync(Telemetry.Valid(temperature: 78.4, produced: 1250));

        Assert.Equal(ProcessOutcome.Stored, result.Outcome);
        var record = Assert.Single(_useCase.Store.Records);
        Assert.Equal(Telemetry.Now, record.DeviceTimestampUtc);
        var machine = _useCase.Store.Machines.Single();
        Assert.Equal(78.4, machine.TemperatureCelsius);
        Assert.Equal(1250, machine.TotalProduced);
        Assert.Single(_useCase.Notifier.Updates);
    }

    [Fact]
    public async Task The_same_message_id_is_processed_only_once()
    {
        var message = Telemetry.Valid(messageId: "demo-001");

        var first = await _useCase.SendAsync(message);
        var second = await _useCase.SendAsync(message);

        Assert.Equal(ProcessOutcome.Stored, first.Outcome);
        Assert.Equal(ProcessOutcome.Duplicate, second.Outcome);
        Assert.Single(_useCase.Store.Records);
    }

    [Fact]
    public async Task An_invalid_message_is_not_stored()
    {
        var result = await _useCase.SendAsync(Telemetry.Valid(temperature: 400));

        Assert.Equal(ProcessOutcome.Invalid, result.Outcome);
        Assert.Empty(_useCase.Store.Records);
    }

    [Fact]
    public async Task A_message_for_an_unknown_machine_is_not_stored()
    {
        var result = await _useCase.SendAsync(Telemetry.Valid() with { MachineId = "GHOST-9" });

        Assert.Equal(ProcessOutcome.UnknownMachine, result.Outcome);
        Assert.Empty(_useCase.Store.Records);
    }

    [Fact]
    public async Task Repeated_hot_readings_raise_one_warning_and_a_cool_reading_resolves_it()
    {
        await _useCase.SendAsync(Telemetry.Valid(temperature: 86, timestamp: Telemetry.Now));
        await _useCase.SendAsync(Telemetry.Valid(temperature: 88, timestamp: Telemetry.Now.AddSeconds(2)));
        await _useCase.SendAsync(Telemetry.Valid(temperature: 90, timestamp: Telemetry.Now.AddSeconds(4)));

        var warning = Assert.Single(_useCase.Store.Alarms);
        Assert.Equal(AlarmSeverity.Warning, warning.Severity);
        Assert.Single(_useCase.Notifier.Created);

        await _useCase.SendAsync(Telemetry.Valid(temperature: 75, timestamp: Telemetry.Now.AddSeconds(6)));

        Assert.Equal(AlarmStatus.Resolved, warning.Status);
        Assert.Single(_useCase.Notifier.Resolved);
    }

    [Fact]
    public async Task A_critical_reading_raises_a_critical_alarm()
    {
        await _useCase.SendAsync(Telemetry.Valid(temperature: 97));

        Assert.Equal(AlarmSeverity.Critical, Assert.Single(_useCase.Store.Alarms).Severity);
    }

    [Fact]
    public async Task A_late_message_is_stored_but_does_not_overwrite_the_newer_state()
    {
        await _useCase.SendAsync(Telemetry.Valid(temperature: 70, timestamp: Telemetry.Now));
        var late = await _useCase.SendAsync(Telemetry.Valid(temperature: 99, timestamp: Telemetry.Now.AddSeconds(-30)));

        Assert.Equal(ProcessOutcome.Stored, late.Outcome);
        Assert.Equal(2, _useCase.Store.Records.Count);
        Assert.Equal(70, _useCase.Store.Machines.Single().TemperatureCelsius);
        Assert.Empty(_useCase.Store.Alarms);
    }

    [Fact]
    public async Task A_failing_live_update_does_not_fail_the_stored_message()
    {
        _useCase.Notifier.Fail = true;

        var result = await _useCase.SendAsync(Telemetry.Valid(temperature: 96));

        Assert.Equal(ProcessOutcome.Stored, result.Outcome);
        Assert.Single(_useCase.Store.Records);
        Assert.Single(_useCase.Store.Alarms);
    }
}
