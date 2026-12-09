using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniFactoryIoT.Application.Abstractions;
using MiniFactoryIoT.Application.Machines;
using MiniFactoryIoT.Domain;

namespace MiniFactoryIoT.Application.Telemetry;

public enum ProcessOutcome
{
    Stored,
    Duplicate,
    Invalid,
    UnknownMachine,
}

public sealed record ProcessTelemetryResult(ProcessOutcome Outcome, IReadOnlyList<string> Errors)
{
    public static ProcessTelemetryResult Of(ProcessOutcome outcome) => new(outcome, []);
}

/// <summary>
/// The use case at the heart of the system: validate a measurement, drop duplicates, store it,
/// update the machine's state, raise or clear alarms, and tell the dashboard.
/// </summary>
public sealed class ProcessTelemetry(
    ITelemetryStore store,
    IMachineNotifier notifier,
    TelemetryValidator validator,
    IOptions<TelemetryOptions> options,
    TimeProvider time,
    ILogger<ProcessTelemetry> logger)
{
    public async Task<ProcessTelemetryResult> HandleAsync(IncomingTelemetry incoming, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(incoming);
        var message = incoming.Message;
        var settings = options.Value;

        var errors = validator.Validate(message, time.GetUtcNow());
        if (errors.Count > 0)
        {
            logger.LogWarning(
                "Rejected telemetry {MessageId} from {Origin}: {Errors}",
                message.MessageId, incoming.Origin, string.Join(" ", errors));
            return new ProcessTelemetryResult(ProcessOutcome.Invalid, errors);
        }

        // MQTT QoS 1 means "at least once": the same message can arrive twice. The message id tells.
        if (await store.MessageExistsAsync(message.MessageId, cancellationToken))
        {
            logger.LogInformation("Skipped duplicate telemetry {MessageId}", message.MessageId);
            return ProcessTelemetryResult.Of(ProcessOutcome.Duplicate);
        }

        var machine = await store.FindMachineAsync(message.MachineId, cancellationToken);
        if (machine is null || !machine.IsActive)
        {
            logger.LogWarning("Rejected telemetry {MessageId}: unknown machine {MachineId}", message.MessageId, message.MachineId);
            return new ProcessTelemetryResult(ProcessOutcome.UnknownMachine, [$"Machine '{message.MachineId}' is not registered."]);
        }

        var record = new TelemetryRecord(
            message.MessageId,
            machine.Id,
            message.TimestampUtc,
            incoming.ReceivedAtUtc,
            message.TemperatureCelsius,
            message.IsRunning,
            message.TotalProduced,
            message.Source);
        store.Add(record);

        var raised = new List<MachineAlarm>();
        var resolved = new List<MachineAlarm>();
        var isNewest = machine.ApplyTelemetry(record);
        if (isNewest)
        {
            var thresholds = new AlarmThresholds(settings.WarningCelsius, settings.CriticalCelsius, settings.ClearMarginCelsius);
            var openAlarms = await store.GetOpenAlarmsAsync(machine.Id, cancellationToken);
            var decision = AlarmRules.Evaluate(record.TemperatureCelsius, openAlarms, thresholds);

            foreach (var alarm in decision.Resolve)
            {
                alarm.Resolve(incoming.ReceivedAtUtc);
                resolved.Add(alarm);
            }

            if (decision.Raise is { } severity)
            {
                var alarm = MachineAlarm.Raise(
                    machine.Id, severity, record.TemperatureCelsius, thresholds.LimitFor(severity), incoming.ReceivedAtUtc);
                store.Add(alarm);
                raised.Add(alarm);
            }
        }
        else
        {
            logger.LogInformation(
                "Stored late telemetry {MessageId}; the machine already has a newer reading", message.MessageId);
        }

        try
        {
            await store.SaveChangesAsync(cancellationToken);
        }
        catch (DuplicateTelemetryException)
        {
            logger.LogInformation("Skipped duplicate telemetry {MessageId} (caught by the unique index)", message.MessageId);
            return ProcessTelemetryResult.Of(ProcessOutcome.Duplicate);
        }

        if (isNewest)
        {
            var openCount = (await store.GetOpenAlarmsAsync(machine.Id, cancellationToken)).Count;
            var machineView = MachineView.From(
                machine, openCount, time.GetUtcNow(), TimeSpan.FromSeconds(settings.OfflineAfterSeconds));
            await NotifyAsync(n => n.TelemetryUpdatedAsync(new TelemetryUpdate(machineView, TelemetryView.From(record)), cancellationToken));
        }

        foreach (var alarm in resolved)
        {
            await NotifyAsync(n => n.AlarmResolvedAsync(AlarmView.From(alarm), cancellationToken));
        }

        foreach (var alarm in raised)
        {
            logger.LogWarning("{Severity} alarm on {MachineId}: {Message}", alarm.Severity, alarm.MachineId, alarm.Message);
            await NotifyAsync(n => n.AlarmCreatedAsync(AlarmView.From(alarm), cancellationToken));
        }

        return ProcessTelemetryResult.Of(ProcessOutcome.Stored);
    }

    /// <summary>
    /// The data is already safe in the database. A dashboard that cannot be reached must not turn
    /// a stored measurement into a failure, so push errors are only logged.
    /// </summary>
    private async Task NotifyAsync(Func<IMachineNotifier, Task> push)
    {
        try
        {
            await push(notifier);
        }
#pragma warning disable CA1031 // Any push failure is logged and ignored on purpose.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            logger.LogError(ex, "Could not push a live update to the dashboard");
        }
    }
}
