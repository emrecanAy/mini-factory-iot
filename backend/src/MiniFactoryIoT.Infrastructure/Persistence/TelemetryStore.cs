using Microsoft.EntityFrameworkCore;
using MiniFactoryIoT.Application.Abstractions;
using MiniFactoryIoT.Domain;
using Npgsql;

namespace MiniFactoryIoT.Infrastructure.Persistence;

internal sealed class TelemetryStore(FactoryDbContext db) : ITelemetryStore
{
    private const string UniqueViolation = "23505";

    public Task<bool> MessageExistsAsync(string messageId, CancellationToken cancellationToken) =>
        db.TelemetryRecords.AnyAsync(r => r.MessageId == messageId, cancellationToken);

    public Task<Machine?> FindMachineAsync(string machineId, CancellationToken cancellationToken) =>
        db.Machines.SingleOrDefaultAsync(m => m.Id == machineId, cancellationToken);

    public async Task<IReadOnlyList<MachineAlarm>> GetOpenAlarmsAsync(string machineId, CancellationToken cancellationToken) =>
        await db.MachineAlarms
            .Where(a => a.MachineId == machineId && a.Status == AlarmStatus.Open)
            .ToListAsync(cancellationToken);

    public void Add(TelemetryRecord record) => db.TelemetryRecords.Add(record);

    public void Add(MachineAlarm alarm) => db.MachineAlarms.Add(alarm);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: UniqueViolation,
            ConstraintName: "ix_telemetry_records_message_id",
        })
        {
            var messageId = db.ChangeTracker.Entries<TelemetryRecord>()
                .Where(e => e.State == EntityState.Added)
                .Select(e => e.Entity.MessageId)
                .FirstOrDefault() ?? "?";
            db.ChangeTracker.Clear();
            throw new DuplicateTelemetryException(messageId, ex);
        }
    }
}
