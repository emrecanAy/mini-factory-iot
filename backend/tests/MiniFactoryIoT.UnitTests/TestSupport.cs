using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MiniFactoryIoT.Application.Abstractions;
using MiniFactoryIoT.Application.Machines;
using MiniFactoryIoT.Application.Telemetry;
using MiniFactoryIoT.Domain;

namespace MiniFactoryIoT.UnitTests;

internal sealed class ManualTime(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

internal static class Telemetry
{
    public static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 30, 0, TimeSpan.Zero);

    public static TelemetryMessage Valid(
        string? messageId = null, double temperature = 78.4, DateTimeOffset? timestamp = null, long produced = 1250) =>
        new(messageId ?? Guid.NewGuid().ToString(), "CONVEYOR-001", timestamp ?? Now, temperature, true, produced, "test");

    public static IncomingTelemetry Incoming(TelemetryMessage message, DateTimeOffset? receivedAt = null) =>
        new(message, receivedAt ?? Now, "test");
}

/// <summary>An in-memory stand-in for the database, enough to drive the use case.</summary>
internal sealed class FakeStore : ITelemetryStore
{
    private readonly List<TelemetryRecord> _pendingRecords = [];
    private readonly List<MachineAlarm> _pendingAlarms = [];

    public List<Machine> Machines { get; } = [new Machine("CONVEYOR-001", "Conveyor Belt 1", "Line 1", Telemetry.Now.AddDays(-1))];

    public List<TelemetryRecord> Records { get; } = [];

    public List<MachineAlarm> Alarms { get; } = [];

    public Task<bool> MessageExistsAsync(string messageId, CancellationToken cancellationToken) =>
        Task.FromResult(Records.Any(r => r.MessageId == messageId));

    public Task<Machine?> FindMachineAsync(string machineId, CancellationToken cancellationToken) =>
        Task.FromResult(Machines.SingleOrDefault(m => m.Id == machineId));

    public Task<IReadOnlyList<MachineAlarm>> GetOpenAlarmsAsync(string machineId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<MachineAlarm>>(
            Alarms.Concat(_pendingAlarms).Where(a => a.MachineId == machineId && a.Status == AlarmStatus.Open).ToList());

    public void Add(TelemetryRecord record) => _pendingRecords.Add(record);

    public void Add(MachineAlarm alarm) => _pendingAlarms.Add(alarm);

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        var duplicate = _pendingRecords.FirstOrDefault(p => Records.Any(r => r.MessageId == p.MessageId));
        if (duplicate is not null)
        {
            _pendingRecords.Clear();
            _pendingAlarms.Clear();
            throw new DuplicateTelemetryException(duplicate.MessageId, new InvalidOperationException("unique"));
        }

        Records.AddRange(_pendingRecords);
        Alarms.AddRange(_pendingAlarms);
        _pendingRecords.Clear();
        _pendingAlarms.Clear();
        return Task.CompletedTask;
    }
}

internal sealed class RecordingNotifier : IMachineNotifier
{
    public bool Fail { get; set; }

    public List<TelemetryUpdate> Updates { get; } = [];

    public List<AlarmView> Created { get; } = [];

    public List<AlarmView> Resolved { get; } = [];

    public Task TelemetryUpdatedAsync(TelemetryUpdate update, CancellationToken cancellationToken) =>
        Record(() => Updates.Add(update));

    public Task AlarmCreatedAsync(AlarmView alarm, CancellationToken cancellationToken) =>
        Record(() => Created.Add(alarm));

    public Task AlarmResolvedAsync(AlarmView alarm, CancellationToken cancellationToken) =>
        Record(() => Resolved.Add(alarm));

    private Task Record(Action add)
    {
        if (Fail)
        {
            throw new InvalidOperationException("SignalR is down");
        }

        add();
        return Task.CompletedTask;
    }
}

internal sealed class UseCase
{
    public UseCase()
    {
        var options = Options.Create(new TelemetryOptions());
        Handler = new ProcessTelemetry(
            Store, Notifier, new TelemetryValidator(options), options, Time, NullLogger<ProcessTelemetry>.Instance);
    }

    public FakeStore Store { get; } = new();

    public RecordingNotifier Notifier { get; } = new();

    public ManualTime Time { get; } = new(Telemetry.Now);

    public ProcessTelemetry Handler { get; }

    public Task<ProcessTelemetryResult> SendAsync(TelemetryMessage message) =>
        Handler.HandleAsync(Telemetry.Incoming(message, Time.Now), TestContext.Current.CancellationToken);
}
