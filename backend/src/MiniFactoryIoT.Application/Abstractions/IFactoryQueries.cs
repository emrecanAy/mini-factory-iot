using MiniFactoryIoT.Application.Machines;
using MiniFactoryIoT.Domain;

namespace MiniFactoryIoT.Application.Abstractions;

/// <summary>Read side for the REST API.</summary>
public interface IFactoryQueries
{
    Task<IReadOnlyList<MachineView>> GetMachinesAsync(CancellationToken cancellationToken);

    Task<MachineView?> GetMachineAsync(string machineId, CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<TelemetryView>> GetTelemetryAsync(string machineId, int take, CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<AlarmView>> GetAlarmsAsync(
        string? machineId, AlarmStatus? status, int take, CancellationToken cancellationToken);
}
