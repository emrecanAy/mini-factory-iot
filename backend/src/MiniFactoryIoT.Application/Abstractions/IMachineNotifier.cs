using MiniFactoryIoT.Application.Machines;

namespace MiniFactoryIoT.Application.Abstractions;

/// <summary>Pushes changes to whoever is watching (the dashboard, over SignalR).</summary>
public interface IMachineNotifier
{
    Task TelemetryUpdatedAsync(TelemetryUpdate update, CancellationToken cancellationToken);

    Task AlarmCreatedAsync(AlarmView alarm, CancellationToken cancellationToken);

    Task AlarmResolvedAsync(AlarmView alarm, CancellationToken cancellationToken);
}
