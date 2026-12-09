using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MiniFactoryIoT.Application.Abstractions;
using MiniFactoryIoT.Application.Machines;
using MiniFactoryIoT.Application.Telemetry;
using MiniFactoryIoT.Domain;

namespace MiniFactoryIoT.Infrastructure.Persistence;

internal sealed class FactoryQueries(FactoryDbContext db, IOptions<TelemetryOptions> options, TimeProvider time) : IFactoryQueries
{
    private TimeSpan OfflineAfter => TimeSpan.FromSeconds(options.Value.OfflineAfterSeconds);

    public async Task<IReadOnlyList<MachineView>> GetMachinesAsync(CancellationToken cancellationToken)
    {
        var machines = await db.Machines.AsNoTracking().OrderBy(m => m.Id).ToListAsync(cancellationToken);
        var openCounts = await OpenAlarmCountsAsync(cancellationToken);
        var now = time.GetUtcNow();
        return machines
            .Select(m => MachineView.From(m, openCounts.GetValueOrDefault(m.Id), now, OfflineAfter))
            .ToList();
    }

    public async Task<MachineView?> GetMachineAsync(string machineId, CancellationToken cancellationToken)
    {
        var machine = await db.Machines.AsNoTracking().SingleOrDefaultAsync(m => m.Id == machineId, cancellationToken);
        if (machine is null)
        {
            return null;
        }

        var openCount = await db.MachineAlarms.CountAsync(
            a => a.MachineId == machineId && a.Status == AlarmStatus.Open, cancellationToken);
        return MachineView.From(machine, openCount, time.GetUtcNow(), OfflineAfter);
    }

    public async Task<IReadOnlyList<TelemetryView>> GetTelemetryAsync(string machineId, int take, CancellationToken cancellationToken)
    {
        var records = await db.TelemetryRecords.AsNoTracking()
            .Where(r => r.MachineId == machineId)
            .OrderByDescending(r => r.DeviceTimestampUtc)
            .ThenByDescending(r => r.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
        return records.Select(TelemetryView.From).ToList();
    }

    public async Task<IReadOnlyList<AlarmView>> GetAlarmsAsync(
        string? machineId, AlarmStatus? status, int take, CancellationToken cancellationToken)
    {
        var query = db.MachineAlarms.AsNoTracking();
        if (machineId is not null)
        {
            query = query.Where(a => a.MachineId == machineId);
        }

        if (status is { } wanted)
        {
            query = query.Where(a => a.Status == wanted);
        }

        var alarms = await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .ThenByDescending(a => a.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
        return alarms.Select(AlarmView.From).ToList();
    }

    private Task<Dictionary<string, int>> OpenAlarmCountsAsync(CancellationToken cancellationToken) =>
        db.MachineAlarms
            .Where(a => a.Status == AlarmStatus.Open)
            .GroupBy(a => a.MachineId)
            .Select(g => new { MachineId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.MachineId, x => x.Count, cancellationToken);
}
