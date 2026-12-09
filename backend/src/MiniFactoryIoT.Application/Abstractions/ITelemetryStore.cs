using MiniFactoryIoT.Domain;

namespace MiniFactoryIoT.Application.Abstractions;

/// <summary>What processing a message needs from storage, and nothing more.</summary>
public interface ITelemetryStore
{
    Task<bool> MessageExistsAsync(string messageId, CancellationToken cancellationToken);

    Task<Machine?> FindMachineAsync(string machineId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MachineAlarm>> GetOpenAlarmsAsync(string machineId, CancellationToken cancellationToken);

    void Add(TelemetryRecord record);

    void Add(MachineAlarm alarm);

    /// <exception cref="DuplicateTelemetryException">The message id is already stored.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>The database refused a message id it already has (a second delivery that raced the first).</summary>
public sealed class DuplicateTelemetryException(string messageId, Exception inner)
    : Exception($"Telemetry message '{messageId}' is already stored.", inner);
