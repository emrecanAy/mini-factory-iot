using Microsoft.EntityFrameworkCore;
using MiniFactoryIoT.Domain;

namespace MiniFactoryIoT.Infrastructure.Persistence;

public sealed class FactoryDbContext(DbContextOptions<FactoryDbContext> options) : DbContext(options)
{
    /// <summary>The demo machine. Seeded by the migration so a fresh database is ready at once.</summary>
    public static readonly Machine DemoMachine = new(
        "CONVEYOR-001", "Conveyor Belt 1", "Line 1", new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));

    public DbSet<Machine> Machines => Set<Machine>();

    public DbSet<TelemetryRecord> TelemetryRecords => Set<TelemetryRecord>();

    public DbSet<MachineAlarm> MachineAlarms => Set<MachineAlarm>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Machine>(machine =>
        {
            machine.ToTable("machines");
            machine.HasKey(m => m.Id);
            machine.Property(m => m.Id).HasMaxLength(100);
            machine.Property(m => m.Name).HasMaxLength(200);
            machine.Property(m => m.Location).HasMaxLength(200);
            machine.HasData(new
            {
                DemoMachine.Id,
                DemoMachine.Name,
                DemoMachine.Location,
                DemoMachine.IsActive,
                DemoMachine.CreatedAtUtc,
            });
        });

        modelBuilder.Entity<TelemetryRecord>(record =>
        {
            record.ToTable("telemetry_records");
            record.HasKey(r => r.Id);
            record.Property(r => r.MessageId).HasMaxLength(100);
            record.Property(r => r.MachineId).HasMaxLength(100);
            record.Property(r => r.Source).HasMaxLength(100);

            // The database is the last line against duplicates: two deliveries racing past the
            // application's "already seen?" check still cannot both be stored.
            record.HasIndex(r => r.MessageId).IsUnique();
            record.HasIndex(r => new { r.MachineId, r.DeviceTimestampUtc });
            record.HasOne<Machine>().WithMany().HasForeignKey(r => r.MachineId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MachineAlarm>(alarm =>
        {
            alarm.ToTable("machine_alarms");
            alarm.HasKey(a => a.Id);
            alarm.Property(a => a.MachineId).HasMaxLength(100);
            alarm.Property(a => a.Message).HasMaxLength(300);
            alarm.Property(a => a.Severity).HasConversion<string>().HasMaxLength(20);
            alarm.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            alarm.HasIndex(a => new { a.MachineId, a.CreatedAtUtc });

            // At most one open alarm per machine and severity, enforced by the database too.
            alarm.HasIndex(a => new { a.MachineId, a.Severity })
                .IsUnique()
                .HasFilter("status = 'Open'")
                .HasDatabaseName("ix_machine_alarms_one_open_per_severity");
            alarm.HasOne<Machine>().WithMany().HasForeignKey(a => a.MachineId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
