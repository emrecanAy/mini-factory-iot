# Architecture

This page explains how the backend is put together and why. For running the project, see the [README](../README.md).

## Layers

```mermaid
flowchart TB
    API["<b>Api</b><br/>Program.cs, REST endpoints,<br/>MachineHub, SignalRMachineNotifier"]
    INF["<b>Infrastructure</b><br/>MqttTelemetrySource, TelemetryPayloadParser,<br/>FactoryDbContext, TelemetryStore, FactoryQueries,<br/>TelemetryProcessor, health checks"]
    APP["<b>Application</b><br/>ProcessTelemetry, TelemetryValidator, TelemetryQueue,<br/>ITelemetrySource, ITelemetryStore, IMachineNotifier, IFactoryQueries"]
    DOM["<b>Domain</b><br/>Machine, TelemetryRecord, MachineAlarm, AlarmRules"]
    API --> INF
    API --> APP
    INF --> APP
    APP --> DOM
```

| Layer | Knows about | Must not know about |
| --- | --- | --- |
| **Domain** | Nothing outside itself | Any framework |
| **Application** | Domain; `Microsoft.Extensions.*` abstractions | MQTTnet, EF Core, Npgsql, SignalR, HTTP |
| **Infrastructure** | Application and Domain; MQTTnet, EF Core, Npgsql | HTTP endpoints, SignalR |
| **Api** | Everything, to wire it up | — |

The rule that matters most for the real-device path is the second row. The Application layer only sees a normalized `TelemetryMessage`. Where it came from (MQTT, OPC UA, Modbus, a test) is an Infrastructure detail.

## Path of one message

```mermaid
sequenceDiagram
    autonumber
    participant D as Device / simulator
    participant B as Mosquitto
    participant S as MqttTelemetrySource
    participant Q as TelemetryQueue (bounded, 1000)
    participant P as TelemetryProcessor
    participant U as ProcessTelemetry
    participant DB as PostgreSQL
    participant H as SignalR hub
    participant W as Dashboard

    D->>B: PUBLISH QoS 1 factory/line-1/conveyor-001/telemetry
    B->>S: deliver
    S->>S: parse JSON, size limit, topic == machineId
    S->>Q: enqueue (waits if full)
    S-->>B: PUBACK
    P->>Q: read (single reader, in order)
    P->>U: HandleAsync
    U->>U: validate
    U->>DB: messageId already stored?
    U->>DB: load machine
    U->>U: newer than current state? update state, evaluate alarms
    U->>DB: SaveChanges (one transaction)
    U->>H: TelemetryUpdated, AlarmCreated / AlarmResolved
    H->>W: push to group machine-CONVEYOR-001
```

`ProcessTelemetry.HandleAsync` returns one of `Stored`, `Duplicate`, `Invalid` or `UnknownMachine`. Only `Stored` reaches step 13.

## Decisions

### The device boundary is an interface

```csharp
public interface ITelemetrySource
{
    string Name { get; }
    bool IsConnected { get; }
    Task StartAsync(CancellationToken cancellationToken);
}
```

`TelemetrySourceHost` starts every registered source. A source's only job is to turn device data into `IncomingTelemetry` and put it in the queue. Adding OPC UA means a new class and one DI line. See [real-device-integration.md](real-device-integration.md).

### MQTT session and delivery

| Setting | Value | Reason |
| --- | --- | --- |
| Protocol | MQTT 5 | Session expiry and reason codes. |
| QoS | 1 | No silent loss. Duplicates are possible and handled. |
| Client id | fixed (`mini-factory-api`) | The broker recognizes the API after a restart. |
| Clean start | `false`, session expiry 1 h | The broker keeps the subscription and queued messages while the API is down or restarting. |
| Topic filter | `factory/+/+/telemetry` | All lines and machines. The machine segment must match `machineId` in the body. |
| Reconnect | 1, 2, 4 … 30 s | Backoff so a dead broker is not hammered. |

A fixed client id has a consequence: two API instances with the same id would kick each other off the broker. Scaling out needs shared subscriptions (`$share/api/factory/+/+/telemetry`) and a client id per instance.

### Exactly-once storage

MQTT QoS 1 is "at least once". The API turns that into "stored once":

1. `ProcessTelemetry` checks if the `messageId` exists before doing any work.
2. If two copies race past the check, the unique index `ix_telemetry_records_message_id` rejects the second insert. `TelemetryStore` maps that PostgreSQL error (23505) to `DuplicateTelemetryException`, and the use case reports `Duplicate`.

### Ordering, back-pressure and retries

The MQTT callback does as little as possible: parse and enqueue. One `TelemetryProcessor` reads the queue, so messages are handled one at a time in arrival order. That keeps machine state and alarm decisions simple, with no locking.

- **Queue full:** `Channel` is bounded with `FullMode.Wait`. The MQTT callback waits, acknowledgements slow down, and the broker holds the backlog (`max_queued_messages 1000` in `mosquitto.conf`).
- **Database down:** transient errors (`NpgsqlException.IsTransient`, timeouts, socket errors) are retried for the same message with backoff, 1 s doubling up to 30 s. Nothing behind it is processed out of order. `/health` returns 503 while the database is unreachable.
- **Anything else** (a bug, a constraint violation that is not a duplicate) is logged with the `messageId` and that message is dropped, so one poison message cannot block the line.

**Known gap.** The message is acknowledged to the broker once it is enqueued, not once it is stored. If the process crashes with messages in the queue, those are lost. Acknowledging after the database write (MQTTnet supports manual acknowledgement) closes the gap, at the price of one round trip per message.

### Time

| Timestamp | Set by | Used for |
| --- | --- | --- |
| `DeviceTimestampUtc` | the device | Ordering readings, the chart, "late message" detection |
| `ReceivedAtUtc` | the API (`TimeProvider`) | Online/offline, troubleshooting delays |

- Timestamps must carry a zone and be UTC (`Z`). A local time without a zone is ambiguous, so it is rejected.
- Readings more than 5 minutes in the future are rejected: a broken device clock should not become the newest state.
- A reading older than the machine's current one is stored but does not change state or alarms.
- Online means "a reading arrived in the last 10 seconds", judged on server time.
- `TimeProvider` is injected everywhere, so tests control the clock.

### Alarms

```text
temperature  ─────────────────────────────────────────────►
             normal        │ Warning       │ Critical
                           85              95
clears below:          83 ┘            93 ┘          (limit − 2 °C)
```

- `AlarmRules.Evaluate` is a pure function. Given the temperature and the open alarms, it returns what to raise and what to resolve.
- A reading opens the alarm for its own level: 88 °C opens Warning, 96 °C opens Critical. A Warning that is already open stays open when Critical arrives. Each level clears on its own.
- At most one open alarm per machine and level. The rule is in code, and a partial unique index `(machine_id, severity) WHERE status = 'Open'` enforces it in the database.
- Thresholds are settings (`Telemetry:WarningCelsius`, `CriticalCelsius`, `ClearMarginCelsius`).

### Data model

```mermaid
erDiagram
    machines ||--o{ telemetry_records : has
    machines ||--o{ machine_alarms : has
    machines {
        text id PK
        text name
        text location
        bool is_active
        double temperature_celsius "current state"
        bool is_running "current state"
        bigint total_produced "current state"
        timestamptz last_device_timestamp_utc
        timestamptz last_received_at_utc
    }
    telemetry_records {
        bigint id PK
        text message_id UK
        text machine_id FK
        timestamptz device_timestamp_utc
        timestamptz received_at_utc
        double temperature_celsius
        bool is_running
        bigint total_produced
        text source
    }
    machine_alarms {
        bigint id PK
        text machine_id FK
        text severity "Warning | Critical"
        text status "Open | Resolved"
        text message
        double temperature_celsius
        timestamptz created_at_utc
        timestamptz resolved_at_utc
    }
```

The current state is kept on `machines` instead of being computed from the latest telemetry row, so the dashboard's first query is a single-row read. Migrations run on startup in this demo (`Database:MigrateOnStartup`). A production deployment would run them as a separate step.

### Real-time updates

- Hub: `/hubs/machines`. Clients call `JoinMachine(id)` and get events only for that machine (group `machine-{id}`).
- Events: `TelemetryUpdated` (machine state + the new reading), `AlarmCreated`, `AlarmResolved`.
- Push happens after the database commit, so the dashboard never shows something that was rolled back. If the push fails, it is logged. The data is safe and the dashboard catches up on its next REST load.
- The dashboard loads over REST first, then subscribes. After a reconnect it rejoins the group and reloads over REST, because events sent while it was disconnected are gone.

### Health

`GET /health` returns JSON with an entry per check:

| Check | Healthy | Degraded | Unhealthy |
| --- | --- | --- | --- |
| `database` | query succeeds | — | cannot connect (HTTP 503) |
| `telemetry-source` | connected to broker | not connected | — |

The broker being down is Degraded, not Unhealthy: the API still serves history and keeps retrying.

## Tests and where they live

| Concern | Test |
| --- | --- |
| Validation rules | `TelemetryValidatorTests` |
| Thresholds, hysteresis, no duplicate alarms | `AlarmRulesTests`, `ProcessTelemetryTests` |
| Duplicates, late messages, unknown machine | `ProcessTelemetryTests` |
| JSON, size limit, topic/machine mismatch | `TelemetryPayloadParserTests` |
| Offline window | `MachineTests` |
| Real MQTT → PostgreSQL → SignalR | `TelemetryPipelineTests` (Testcontainers) |
| REST contract and errors | `ApiTests` |
| Broker restart, database outage, README commands | `end-to-end` job in `.github/workflows/ci.yml` |
