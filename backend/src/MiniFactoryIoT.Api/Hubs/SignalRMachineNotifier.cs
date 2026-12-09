using Microsoft.AspNetCore.SignalR;
using MiniFactoryIoT.Application.Abstractions;
using MiniFactoryIoT.Application.Machines;

namespace MiniFactoryIoT.Api.Hubs;

/// <summary>The Application layer says "tell the watchers"; this is how, over SignalR.</summary>
internal sealed class SignalRMachineNotifier(IHubContext<MachineHub> hub) : IMachineNotifier
{
    public const string TelemetryUpdated = nameof(TelemetryUpdated);
    public const string AlarmCreated = nameof(AlarmCreated);
    public const string AlarmResolved = nameof(AlarmResolved);

    public Task TelemetryUpdatedAsync(TelemetryUpdate update, CancellationToken cancellationToken) =>
        hub.Clients.Group(MachineHub.GroupFor(update.Machine.MachineId))
            .SendAsync(TelemetryUpdated, update, cancellationToken);

    public Task AlarmCreatedAsync(AlarmView alarm, CancellationToken cancellationToken) =>
        hub.Clients.Group(MachineHub.GroupFor(alarm.MachineId)).SendAsync(AlarmCreated, alarm, cancellationToken);

    public Task AlarmResolvedAsync(AlarmView alarm, CancellationToken cancellationToken) =>
        hub.Clients.Group(MachineHub.GroupFor(alarm.MachineId)).SendAsync(AlarmResolved, alarm, cancellationToken);
}
