using Microsoft.AspNetCore.SignalR;

namespace MiniFactoryIoT.Api.Hubs;

/// <summary>
/// Live updates for the dashboard. A client joins the group of the machine it shows
/// (<c>machine-CONVEYOR-001</c>) and receives only that machine's events.
/// </summary>
public sealed class MachineHub : Hub
{
    public const string Path = "/hubs/machines";

    public static string GroupFor(string machineId) => $"machine-{machineId}";

    public Task JoinMachine(string machineId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(machineId));

    public Task LeaveMachine(string machineId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupFor(machineId));
}
