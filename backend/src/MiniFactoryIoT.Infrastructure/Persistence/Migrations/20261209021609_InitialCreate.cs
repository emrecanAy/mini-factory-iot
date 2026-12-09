using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MiniFactoryIoT.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261209021609_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "machines",
            columns: table => new
            {
                id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                temperature_celsius = table.Column<double>(type: "double precision", nullable: true),
                is_running = table.Column<bool>(type: "boolean", nullable: true),
                total_produced = table.Column<long>(type: "bigint", nullable: true),
                last_device_timestamp_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_received_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_machines", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "machine_alarms",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                machine_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                severity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                message = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                temperature_celsius = table.Column<double>(type: "double precision", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                resolved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_machine_alarms", x => x.id);
                table.ForeignKey(
                    name: "fk_machine_alarms_machines_machine_id",
                    column: x => x.machine_id,
                    principalTable: "machines",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "telemetry_records",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                message_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                machine_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                device_timestamp_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                received_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                temperature_celsius = table.Column<double>(type: "double precision", nullable: false),
                is_running = table.Column<bool>(type: "boolean", nullable: false),
                total_produced = table.Column<long>(type: "bigint", nullable: false),
                source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_telemetry_records", x => x.id);
                table.ForeignKey(
                    name: "fk_telemetry_records_machines_machine_id",
                    column: x => x.machine_id,
                    principalTable: "machines",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            table: "machines",
            columns: new[] { "id", "created_at_utc", "is_active", "is_running", "last_device_timestamp_utc", "last_received_at_utc", "location", "name", "temperature_celsius", "total_produced" },
            values: new object[] { "CONVEYOR-001", new DateTimeOffset(new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, null, null, null, "Line 1", "Conveyor Belt 1", null, null });

        migrationBuilder.CreateIndex(
            name: "ix_machine_alarms_machine_id_created_at_utc",
            table: "machine_alarms",
            columns: new[] { "machine_id", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_machine_alarms_one_open_per_severity",
            table: "machine_alarms",
            columns: new[] { "machine_id", "severity" },
            unique: true,
            filter: "status = 'Open'");

        migrationBuilder.CreateIndex(
            name: "ix_telemetry_records_machine_id_device_timestamp_utc",
            table: "telemetry_records",
            columns: new[] { "machine_id", "device_timestamp_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_telemetry_records_message_id",
            table: "telemetry_records",
            column: "message_id",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "machine_alarms");

        migrationBuilder.DropTable(
            name: "telemetry_records");

        migrationBuilder.DropTable(
            name: "machines");
    }
}
