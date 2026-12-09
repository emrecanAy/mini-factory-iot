# Mini Factory IoT

[![ci](https://github.com/emrecanAy/mini-factory-iot/actions/workflows/ci.yml/badge.svg)](https://github.com/emrecanAy/mini-factory-iot/actions/workflows/ci.yml)

A small, end-to-end industrial IoT monitoring system for one machine: a conveyor belt that reports its motor temperature, whether it is running, and how many items it has produced.

A simulator plays the machine. It publishes telemetry over **MQTT**, a **.NET 11** API consumes it, validates it, stores it in **PostgreSQL**, raises alarms, and pushes every change to a **React 19** dashboard over **SignalR**, so the screen updates without a refresh.

There is no real sensor or PLC here. The data is simulated, and the dashboard says so. The device side sits behind one interface, so a real gateway can replace the simulator without touching the business rules ([docs/real-device-integration.md](docs/real-device-integration.md)).

![Live dashboard](docs/media/01-live-dashboard.gif)

<sub>Every GIF on this page comes from a real run: <a href=".github/workflows/demo-media.yml">a workflow</a> starts Mosquitto, PostgreSQL, the API, the simulator and the dashboard, then drives them with Playwright and a terminal recorder. No screen is mocked.</sub>

---

## Contents

- [A tour of the app](#a-tour-of-the-app)
1. [What it does](#1-what-it-does)
2. [How the data flows](#2-how-the-data-flows)
3. [Technologies, and why](#3-technologies-and-why)
4. [Requirements](#4-requirements)
5. [Start Mosquitto and PostgreSQL](#5-start-mosquitto-and-postgresql)
6. [Run the backend](#6-run-the-backend)
7. [Run the simulator](#7-run-the-simulator)
8. [Run the dashboard](#8-run-the-dashboard)
9. [Send an MQTT message by hand](#9-send-an-mqtt-message-by-hand)
10. [Addresses](#10-addresses)
11. [Message format](#11-message-format)
12. [Troubleshooting](#12-troubleshooting)
13. [Moving to a real PLC or sensor](#13-moving-to-a-real-plc-or-sensor)

Also: [tests](#tests), [design decisions](#design-decisions-and-trade-offs), [project layout](#project-layout), [docs/architecture.md](docs/architecture.md).

---

## A tour of the app

The dashboard watches one machine, **Conveyor Belt 1** (`CONVEYOR-001`). Below, each part of the screen is shown doing its job, followed by what happens behind it.

### The screen at a glance

<img src="docs/media/dashboard.png" alt="Dashboard overview" width="880">

From top to bottom:

| Area | What it tells you |
| --- | --- |
| **Header** | The app name, a *Demo · simulated machine data* tag so nobody mistakes it for a real line, and the state of the live connection to the server (**Live**, **Reconnecting…**, **Disconnected**). |
| **Alarm banner** | Only appears while an alarm is open. Hidden the rest of the time. |
| **Machine** | Name, id and line, an **Online / Offline** badge, and when the last reading arrived ("0 s ago"). |
| **Key figures** | Motor temperature, running state, items produced, open alarms. |
| **Temperature chart** | The last 50 readings, with the 85 °C and 95 °C limits drawn in. |
| **Recent alarms** | Open and resolved alarms with when they were raised and resolved. |
| **Recent telemetry** | The raw readings: device time, server receive time, temperature, state, counter and where the reading came from. |

The design follows the *high-performance HMI* idea used in control rooms (ISA-101): the screen is grey and quiet while everything is normal, and colour is used only for something that needs a person. If a part of the screen turns amber or red, that is the part to look at.

### Live readings

<img src="docs/media/tour-kpis.gif" alt="Key figures updating live" width="880">

The simulator sends a reading every second in this recording (every 2 seconds by default). Each one travels simulator → MQTT broker → API → database, and the API then pushes it to the browser over SignalR. The page never polls or reloads. The cards change as soon as the reading is stored.

- **Motor temperature** shows the latest value and whether it is within limits.
- **State** is *Running* or *Stopped*, as the machine reports it.
- **Produced** is the machine's own counter. The dashboard shows it as-is and does not add anything up itself.
- **Open alarms** counts the alarms that have not cleared yet.

<img src="docs/media/tour-chart.gif" alt="Temperature chart moving" width="806">

The chart scrolls as readings arrive. Its time axis is the **device time**, when the value was measured, not when it arrived. The dashed lines are the alarm limits: amber at 85 °C, red at 95 °C. The bands above them make it easy to see how close the motor is running to a limit.

### When the motor overheats

![Warning then critical alarm, then recovery](docs/media/02-alarm.gif)

In this recording, readings are published by hand (the same way as [section 9](#9-send-an-mqtt-message-by-hand)) so the temperature climbs on cue: 79 → 97 °C, then back down.

1. **86.2 °C, past 85:** the API opens a **Warning** alarm. The banner appears in amber, and the temperature card and the open alarm count turn amber.
2. **96.1 °C, past 95:** a **Critical** alarm opens. The banner turns red and shows the most serious alarm, with *+1 more open* for the Warning still behind it. The trend line runs into the red band.
3. **Cooling down:** each alarm clears on its own when the temperature drops **2 °C below its limit**, so Critical clears below 93 °C and Warning below 83 °C. When nothing is open, the banner disappears and the screen goes grey again.

Up close, while a Warning is already open and the motor keeps heating:

<img src="docs/media/tour-alarm-banner.gif" alt="Alarm banner escalating from warning to critical" width="880">

<img src="docs/media/tour-alarm-list.gif" alt="Alarm list" width="412" align="right">

The **Recent alarms** list keeps the history. Open alarms have a filled badge (amber or red), resolved ones turn grey and show when they cleared.

Why the 2 °C gap? A motor sitting at 85.0 °C would otherwise open and close an alarm on every reading, and a list full of flickering alarms trains people to ignore it. The API also never opens a second alarm of the same level while one is open. A unique index in the database enforces that too.

The limits are settings (`Telemetry:WarningCelsius`, `CriticalCelsius`, `ClearMarginCelsius`). The values here are for the demo. On a real machine they come from the people who run it.

<br clear="right">

### When the belt stops

<img src="docs/media/tour-stopped.gif" alt="Machine stops and restarts" width="880">

The machine reports `isRunning: false`. The state card switches to **Stopped · Counter paused**, the counter stays where it is, and the motor slowly cools. When the belt starts again, the counter moves on from the same number. Stopping is not an alarm: belts stop for many normal reasons. The dashboard just shows it.

### When the machine goes quiet

<img src="docs/media/tour-offline.gif" alt="Machine goes offline and comes back" width="880">

If no reading has arrived for **10 seconds**, the badge turns red and says **Offline**, and the cards say *Last known value* and *Last known state*. The numbers are still shown, because the last known temperature is useful, but they are clearly marked as old. "Seconds ago" keeps counting so you can see how stale they are.

When readings come back, everything returns to normal on its own. In this recording the simulator was restarted, so its counter starts again from 0 (see the [note in section 7](#7-run-the-simulator)).

"Offline" only means "no data for 10 seconds". It cannot tell a stopped machine from a broken cable or a crashed gateway, so the dashboard does not pretend to. The window is a setting (`Telemetry:OfflineAfterSeconds`).

<details>
<summary>Full-screen version</summary>

![Offline and back online](docs/media/03-offline-and-back.gif)

</details>

### When the server goes away

<img src="docs/media/tour-connection.gif" alt="Connection lost and restored" width="880">

Here the API process is stopped for about 10 seconds and started again while the simulator keeps running:

1. The header switches to **Reconnecting…**: the browser lost its SignalR connection and is retrying (after 0, 2, 5 and 10 seconds).
2. No readings reach the screen, so after 10 seconds the machine shows **Offline**.
3. The API comes back. The broker kept every reading the simulator published in the meantime, because the API uses a *persistent MQTT session* and QoS 1. The API stores the backlog.
4. The browser reconnects (**Live**), rejoins the machine's updates and reloads the latest data over REST, so the gap in the chart and the table is filled in.

<details>
<summary>Full-screen version</summary>

![API restart](docs/media/04-api-restart.gif)

</details>

### Under the hood

**The simulator.** A small console app that plays the conveyor belt and prints what it sends ([section 7](#7-run-the-simulator)):

<img src="docs/media/term-simulator.gif" alt="Simulator in a terminal" width="846">

**What is on the wire.** Any MQTT client can listen in. Here `mosquitto_sub` subscribes to `factory/#` and prints four messages from the simulator: the topic, then the JSON ([section 11](#11-message-format)):

<img src="docs/media/term-subscribe.gif" alt="mosquitto_sub showing telemetry messages" width="880">

**The same message twice.** With QoS 1, the broker resends a message until it is acknowledged, so a message can arrive twice. Here one reading is published twice with the same `messageId`. The API receives both, stores the first and skips the second, and the database holds one row:

<img src="docs/media/term-duplicate.gif" alt="Duplicate message is stored once" width="880">

**The REST API.** Everything the dashboard shows can also be read from the API. Swagger UI lets you try it in the browser ([section 10](#10-addresses)):

<img src="docs/media/05-swagger.gif" alt="Calling the API from Swagger UI" width="880">

## 1. What it does

- Receives telemetry from the machine every 2 seconds over MQTT.
- Rejects bad messages (broken JSON, missing fields, impossible temperatures, negative counters, non-UTC timestamps, unknown machines) and keeps going.
- Stores each message **exactly once**, even when MQTT delivers it twice.
- Keeps the machine's current state and marks it **offline** when nothing has arrived for 10 seconds.
- Raises a **Warning** alarm at 85 °C and a **Critical** alarm at 95 °C. It never opens the same alarm twice, and it resolves an alarm when the temperature falls 2 °C below the limit.
- Pushes every change to the dashboard in real time and reconnects by itself when the broker, the database or the browser connection drops.

## 2. How the data flows

```mermaid
flowchart LR
    SIM["Simulator<br/>(plays the machine)"] -- "publish, QoS 1<br/>factory/line-1/conveyor-001/telemetry" --> MQ[("Mosquitto<br/>MQTT broker")]
    MQ -- "subscribe<br/>factory/+/+/telemetry" --> API

    subgraph API [".NET API"]
        direction TB
        SRC["MqttTelemetrySource<br/>parse + check topic"] --> Q["bounded queue"]
        Q --> P["ProcessTelemetry<br/>validate, dedupe, state, alarms"]
    end

    P -- "store" --> DB[("PostgreSQL")]
    P -- "TelemetryUpdated<br/>AlarmCreated / AlarmResolved" --> HUB["SignalR hub"]
    HUB -- "WebSocket" --> UI["React dashboard"]
    UI -- "REST on first load<br/>and after reconnect" --> API
```

In plain words:

1. **The machine measures.** The simulator produces a reading: temperature, running or stopped, and the production counter. It puts a unique `messageId` and a UTC timestamp on it.
2. **It publishes to a topic.** It sends the JSON to the broker under `factory/line-1/conveyor-001/telemetry`. It does not know who is listening.
3. **The broker delivers.** Mosquitto forwards the message to every client subscribed to a matching topic. Here that is the API, subscribed to `factory/+/+/telemetry` (`+` matches one level).
4. **The API checks it.** The JSON must parse, the fields must be valid, and the device in the topic must match the `machineId` in the body.
5. **The API stores it once.** A duplicate `messageId` is skipped. A unique index in the database is the second line of defence.
6. **The API decides.** It updates the machine's state, opens or resolves alarms, and saves everything in one transaction.
7. **The dashboard updates.** SignalR pushes the new reading and any alarm change to the browser. When the page opens, or the connection comes back, the dashboard reloads history over REST.

### MQTT in four words

| Term | Meaning | Here |
| --- | --- | --- |
| **Publisher** | Sends messages to a topic. Does not know who receives them. | The simulator (later, a real gateway). |
| **Subscriber** | Asks the broker for messages on topics it cares about. | The .NET API. |
| **Broker** | The post office in the middle. Receives every message and passes it to matching subscribers. Publisher and subscriber never talk directly. | Mosquitto. |
| **Topic** | The address of a message, a path such as `factory/line-1/conveyor-001/telemetry`. Subscribers can use wildcards: `+` for one level, `#` for the rest. | `factory/{line}/{machine}/telemetry`. |

Two more terms come up below. **QoS 1** ("at least once") means the broker resends a message until the receiver acknowledges it, so nothing is silently lost, but a message can arrive twice. That is why every message carries a `messageId`. A **persistent session** means the broker remembers the API's subscription while it is away and keeps its QoS 1 messages until it comes back.

## 3. Technologies, and why

| Technology | Version | Why it is here |
| --- | --- | --- |
| **Eclipse Mosquitto** | 2.0 (Docker) | The most common open-source MQTT broker. It is light and needs no setup beyond one config file. |
| **MQTT 5** | | The usual protocol between factory gateways and IT systems. It is cheap on the wire, has delivery guarantees (QoS), and decouples devices from consumers. |
| **.NET / ASP.NET Core** | 11 | One process hosts the MQTT consumer (a background service), the REST API and the SignalR hub. |
| **MQTTnet** | 5.2 | The standard .NET MQTT client, used by both the API and the simulator. |
| **PostgreSQL** | 18 (Docker) | A reliable relational store. Unique and partial indexes enforce "store once" and "one open alarm per level" in the database itself. |
| **EF Core + Npgsql** | 11 | Migrations and mapping. Table and column names are snake_case. |
| **SignalR** | 11 | Pushes updates to the browser over WebSockets, with automatic reconnect and groups per machine. |
| **React + TypeScript + Vite** | 19.3 / 6.0 / 8.4 | The dashboard. Charts use Recharts. |
| **xUnit v3, Testcontainers, Vitest** | | Unit tests, integration tests against a real PostgreSQL and a real Mosquitto in containers, and frontend tests. |

The backend follows Clean Architecture: **Domain** (machine, alarm rules, no dependencies) → **Application** (use case, validation, interfaces) → **Infrastructure** (MQTT, EF Core, background services) → **Api** (HTTP, SignalR). The Application layer knows nothing about MQTT or EF Core. More in [docs/architecture.md](docs/architecture.md).

## 4. Requirements

| Tool | Version | Check |
| --- | --- | --- |
| Docker Desktop (Windows/macOS) or Docker Engine with Compose v2 | recent | `docker compose version` |
| .NET SDK | 11.0.100 or newer | `dotnet --version` |
| Node.js | 22 or newer (CI uses 24) | `node --version` |
| Git | any | `git --version` |

Ports used: `1883` (MQTT), `5432` (PostgreSQL), `5080` (API), `5173` (dashboard).

Optional: [MQTT Explorer](https://mqtt-explorer.com/), a desktop app for watching topics. Connect it to `localhost:1883` with no username or password.

> **How these instructions were checked.** Every command in sections 5 to 9 runs in the [`end-to-end` CI job](.github/workflows/ci.yml) on Ubuntu, including the PowerShell script (under PowerShell 7). Plain Windows PowerShell 5.1 on a Windows machine is not part of CI. The PowerShell commands avoid anything 7-only, but they have not been run there.

```bash
git clone https://github.com/emrecanAy/mini-factory-iot.git
cd mini-factory-iot
```

All commands below run from the repository root unless a step says otherwise.

## 5. Start Mosquitto and PostgreSQL

Create the local settings file once. It holds the database password for your machine only and is ignored by git.

**bash / macOS / Linux**

```bash
cp infrastructure/.env.example infrastructure/.env
docker compose -f infrastructure/docker-compose.yml up -d --wait
```

**Windows PowerShell**

```powershell
Copy-Item infrastructure/.env.example infrastructure/.env
docker compose -f infrastructure/docker-compose.yml up -d --wait
```

`--wait` returns when both containers report healthy. Check with:

```bash
docker compose -f infrastructure/docker-compose.yml ps
```

Both `mosquitto` and `postgres` should show `healthy`. To stop them later, run `docker compose -f infrastructure/docker-compose.yml down`. Add `-v` to also delete the stored data.

## 6. Run the backend

Same command in bash and PowerShell:

```bash
dotnet run --project backend/src/MiniFactoryIoT.Api
```

On start the API applies database migrations (retrying while PostgreSQL warms up), seeds the machine `CONVEYOR-001`, connects to the broker and subscribes. You should see lines like:

```text
Database is up to date
Connected to MQTT broker localhost:1883 (session resumed: False)
Subscribed to factory/+/+/telemetry
Now listening on: http://localhost:5080
```

Open http://localhost:5080/health. `"status": "Healthy"` means the database and the broker are both reachable.

The connection string in `appsettings.json` matches `infrastructure/.env.example`. If you change the password in `.env`, change it there too, or override it without editing files:

```bash
ConnectionStrings__Postgres="Host=localhost;Port=5432;Database=minifactory;Username=minifactory;Password=..." dotnet run --project backend/src/MiniFactoryIoT.Api
```

```powershell
$env:ConnectionStrings__Postgres = "Host=localhost;Port=5432;Database=minifactory;Username=minifactory;Password=..."
dotnet run --project backend/src/MiniFactoryIoT.Api
```

The solution file is `backend/MiniFactoryIoT.slnx`, the XML solution format that the .NET 10+ SDK uses by default. Visual Studio 2022 17.13+, Rider and `dotnet build` all open it.

## 7. Run the simulator

In a second terminal (same command in bash and PowerShell):

```bash
dotnet run --project simulator/MiniFactoryIoT.Simulator
```

Every 2 seconds it publishes one reading and prints a summary:

```text
Connected to the broker.
03:58:08   72.8 °C  running  produced     2
03:58:10   74.1 °C  running  produced     4
03:58:12   74.9 °C  running  produced     5
```

Readings at or above 85 °C are marked `WARNING`, at or above 95 °C `CRITICAL`. There is a recording of it in the [tour](#under-the-hood).

Options (add them after `--`):

| Option | Default | Meaning |
| --- | --- | --- |
| `--machine-id` | `CONVEYOR-001` | Machine to simulate. The API rejects machines it does not know. |
| `--broker` | `localhost:1883` | Broker host and port. |
| `--interval-seconds` | `2` | Seconds between messages. |
| `--line` | `line-1` | Production line, the second level of the topic. |
| `--seed` | random | Fixed seed, to replay exactly the same run. |
| `--count` | `0` | Stop after this many messages. `0` runs until Ctrl+C. |

```bash
dotnet run --project simulator/MiniFactoryIoT.Simulator -- --interval-seconds 1 --seed 42
```

How the simulated machine behaves:

- The temperature drifts slowly between 65 and 85 °C.
- Now and then it overheats to 87 to 92 °C. Less often it goes past 95 °C.
- Sometimes the belt stops for a few readings. While stopped, the temperature falls and the counter does not move.
- While running, the counter usually goes up by 1 or 2 per reading.

> **The production counter starts from 0 every time the simulator starts.** That is fine for a demo, and the dashboard simply shows the latest value. A real PLC counter survives restarts, and if it ever wraps around or resets, that has to be handled where the counter is turned into production figures.

## 8. Run the dashboard

In a third terminal:

**bash**

```bash
cd frontend
npm install
npm run dev
```

**Windows PowerShell**

```powershell
cd frontend
npm install
npm run dev
```

Open http://localhost:5173. The dashboard loads the current state and history over REST, then connects to SignalR. With the simulator running, the temperature, the chart and the counter change on their own.

The [tour](#a-tour-of-the-app) above walks through every part of the screen.

The API address defaults to `http://localhost:5080`. To change it, copy `frontend/.env.example` to `frontend/.env` and edit `VITE_API_URL`.

## 9. Send an MQTT message by hand

This is the easiest way to see MQTT without any code. You don't need the Mosquitto tools on your machine: the commands run `mosquitto_pub` and `mosquitto_sub` inside the broker container.

**Watch the topic** (terminal A, leave it running):

```bash
docker compose -f infrastructure/docker-compose.yml exec mosquitto mosquitto_sub -t 'factory/#' -v
```

**Publish one reading** (terminal B). The scripts fill in a fresh `messageId` and the current UTC time:

```bash
scripts/publish-sample.sh            # 78.4 °C
scripts/publish-sample.sh 96.5       # opens a Critical alarm
```

```powershell
.\scripts\publish-sample.ps1
.\scripts\publish-sample.ps1 -Temperature 96.5
```

If PowerShell refuses to run scripts, allow it for this window only: `Set-ExecutionPolicy -Scope Process Bypass`.

**See duplicate handling.** Send the same `messageId` twice. Terminal A shows both deliveries, the API log says `Skipped duplicate telemetry demo-dup-1`, and the database has one row:

```bash
scripts/publish-sample.sh 80 demo-dup-1
scripts/publish-sample.sh 80 demo-dup-1
```

```powershell
.\scripts\publish-sample.ps1 -Temperature 80 -MessageId demo-dup-1
.\scripts\publish-sample.ps1 -Temperature 80 -MessageId demo-dup-1
```

**Single command, no script.** Single quotes keep the JSON intact in both shells, and `-s` reads the message from standard input:

```bash
echo '{"messageId":"demo-001","machineId":"CONVEYOR-001","timestampUtc":"2026-12-09T10:30:00Z","temperatureCelsius":78.4,"isRunning":true,"totalProduced":1250,"source":"manual-test"}' | docker compose -f infrastructure/docker-compose.yml exec -T mosquitto mosquitto_pub -t factory/line-1/conveyor-001/telemetry -q 1 -s
```

```powershell
'{"messageId":"demo-001","machineId":"CONVEYOR-001","timestampUtc":"2026-12-09T10:30:00Z","temperatureCelsius":78.4,"isRunning":true,"totalProduced":1250,"source":"manual-test"}' | docker compose -f infrastructure/docker-compose.yml exec -T mosquitto mosquitto_pub -t factory/line-1/conveyor-001/telemetry -q 1 -s
```

This message has a fixed timestamp. If the machine already has a newer reading, it is stored as history but does not change the current state on the dashboard (see [late messages](#design-decisions-and-trade-offs)). The scripts use the current time, so their messages always show up.

If you have the Mosquitto client tools installed locally, the classic form also works: `mosquitto_pub -h localhost -p 1883 -t factory/line-1/conveyor-001/telemetry -q 1 -m '<json>'`.

**Try a bad message.** Broken JSON is logged and skipped, and the next valid message is processed normally:

```bash
echo 'not json' | docker compose -f infrastructure/docker-compose.yml exec -T mosquitto mosquitto_pub -t factory/line-1/conveyor-001/telemetry -s
```

## 10. Addresses

| What | Address |
| --- | --- |
| Dashboard | http://localhost:5173 |
| Swagger UI (Development only) | http://localhost:5080/swagger |
| OpenAPI document | http://localhost:5080/openapi/v1.json |
| Health | http://localhost:5080/health |
| SignalR hub | http://localhost:5080/hubs/machines |
| MQTT broker | `localhost:1883` |
| PostgreSQL | `localhost:5432`, database `minifactory` |

REST endpoints:

| Method and path | Returns |
| --- | --- |
| `GET /api/machines` | All machines with current state |
| `GET /api/machines/{id}` | One machine (404 if unknown) |
| `GET /api/machines/{id}/telemetry?take=50` | Latest readings, newest first (`take` 1 to 500) |
| `GET /api/machines/{id}/alarms?take=20` | Latest alarms for the machine |
| `GET /api/alarms?status=open` | Alarms across machines, filtered by `open` or `resolved` |

SignalR: clients call `JoinMachine("CONVEYOR-001")` and receive `TelemetryUpdated`, `AlarmCreated` and `AlarmResolved` for that machine.

Swagger UI in action is shown in the [tour](#under-the-hood).

## 11. Message format

Topic: `factory/{line}/{machine-id in lower case}/telemetry`

```json
{
  "messageId": "6f1c2a8e-3d4b-4c55-9a0e-2b7f5e9d1c10",
  "machineId": "CONVEYOR-001",
  "timestampUtc": "2026-12-09T10:30:00Z",
  "temperatureCelsius": 78.4,
  "isRunning": true,
  "totalProduced": 1250,
  "source": "simulator"
}
```

| Field | Rule |
| --- | --- |
| `messageId` | Required, unique per message, at most 100 characters. A repeat is ignored. |
| `machineId` | Required, must be a registered machine, and must match the machine in the topic (case-insensitive). |
| `timestampUtc` | When the device measured. ISO 8601 in UTC, ending in `Z`. At most 5 minutes in the future. |
| `temperatureCelsius` | Between -20 and 250. Anything outside is a sensor fault, not a reading. |
| `isRunning` | `true` or `false`. |
| `totalProduced` | Zero or more. |
| `source` | Free text: `simulator`, `manual-test`, later a gateway name. |

Messages larger than 16 KB are rejected. Limits and thresholds are settings in the `Telemetry` section of `appsettings.json`.

## 12. Troubleshooting

| Symptom | Likely cause and fix |
| --- | --- |
| `docker compose up` says port 5432 or 1883 is in use | Another PostgreSQL or broker is running. Stop it, or change `POSTGRES_PORT` / `MQTT_PORT` in `infrastructure/.env`. If you change the PostgreSQL port, update the connection string too (section 6). |
| `POSTGRES_PASSWORD is required` | You skipped creating `infrastructure/.env` (section 5). |
| API log: `PostgreSQL is not ready (...); attempt 3/10` | The database is still starting. The API retries for about 30 seconds. If it gives up, check `docker compose ps`. |
| API log: `password authentication failed` | The password in `.env` and in the connection string differ. A volume created with an old password keeps it: run `docker compose -f infrastructure/docker-compose.yml down -v` to start fresh. |
| API log: `MQTT broker localhost:1883 is not reachable ... next try in 8s` | The broker is down. The API keeps retrying, with up to 30 s between tries, and `/health` reports `Degraded`. Start the broker and it reconnects by itself. |
| Dashboard: "Cannot reach the API" | The API is not running on port 5080. The page retries every 5 seconds. |
| Dashboard stays "Offline" | No data in the last 10 seconds. Is the simulator running? Is its `--machine-id` registered? The API log says `unknown machine` if not. |
| Dashboard loads data but never says "Live" | SignalR is blocked. The dashboard must be served from `http://localhost:5173`, the origin allowed in `Cors:AllowedOrigins`. |
| A message does not appear | Check the API log. It says why: `Skipped a message ... invalid JSON`, `Rejected telemetry ... temperatureCelsius must be between ...`, `topic ... does not match machineId`, or `Skipped duplicate telemetry`. |
| PowerShell: `running scripts is disabled` | `Set-ExecutionPolicy -Scope Process Bypass`, then run the script again. |
| `dotnet` says SDK 11 not found | Install the .NET 11 SDK. `global.json` asks for 11.0.100 or a newer feature band. |

**What happens when things fail.** The CI job tests each of these against the real stack:

- **The broker restarts.** The API logs `Lost the MQTT broker connection` and reconnects with backoff. Because the session is persistent, the broker keeps QoS 1 messages published while the API was away and delivers them after it reconnects.
- **PostgreSQL stops.** `/health` returns 503. Incoming messages wait in memory, and the processor retries with backoff (`Database unavailable while storing ...; retrying in 4s`). When the database is back, they are stored in order. In CI, the message published during the outage was stored 5 seconds after PostgreSQL restarted.
- **Bad message.** It is logged and skipped. The next one is processed.
- **The dashboard loses its connection.** SignalR reconnects. The dashboard rejoins the machine group and reloads from REST to fill the gap.

## 13. Moving to a real PLC or sensor

The first version is a simulation, and nothing here talks to real hardware. The design keeps that door open:

- Everything that touches a device lives behind `ITelemetrySource` in the Infrastructure layer. Today there is one implementation, `MqttTelemetrySource`. An `OpcUaTelemetrySource` or `ModbusTcpTelemetrySource` would sit next to it.
- Every source turns its data into the same normalized `TelemetryMessage`. Validation, deduplication, state, alarms, storage and SignalR do not change.
- The most likely first step needs no code at all: an industrial gateway that reads the PLC and publishes this JSON format over MQTT.

Safety, briefly: sensors and wiring are installed by qualified automation or electrical staff. The first integration is read-only. Production MQTT uses TLS and authentication. This application never replaces the PLC's safety functions or emergency stop.

The questions to answer before connecting a real machine, and the full checklist, are in **[docs/real-device-integration.md](docs/real-device-integration.md)**.

---

## Tests

```bash
dotnet test --solution backend/MiniFactoryIoT.slnx       # needs Docker for the integration tests
cd frontend && npm test
```

| Suite | Count | What it covers |
| --- | --- | --- |
| Backend unit (xUnit v3) | 40 | Validation rules, thresholds and hysteresis, no duplicate alarms, duplicate `messageId`, late messages, payload parsing, topic/machine mismatch, offline detection |
| Backend integration (Testcontainers) | 12 | Real Mosquitto + PostgreSQL + API: message stored, duplicate stored once, broken JSON then valid message, unknown machine, Warning/Critical alarms, SignalR events, REST endpoints and errors |
| Frontend (Vitest + Testing Library) | 16 | Cards and alarm levels, SignalR event updates the screen, connection status, offline after 10 s, reload after reconnect |
| End to end (CI) | 9 steps | The README commands against the real stack, including broker restart and database outage |

## Design decisions and trade-offs

- **Two clocks.** Each reading keeps the device's `timestampUtc` and the server's receive time. Online/offline uses the server time, so a device with a wrong clock cannot look online forever. The dashboard measures "seconds ago" against the browser clock of the last update for the same reason.
- **Online is an estimate.** "Offline" means "no data for 10 seconds". It does not prove the machine or its network is down. The window is a setting (`Telemetry:OfflineAfterSeconds`).
- **Late messages.** QoS 1 retries can deliver an older reading after a newer one. It is stored as history but does not overwrite the current state or trigger alarms.
- **Exactly-once storage on top of at-least-once delivery.** The API checks the `messageId` first. A unique index catches the rare race, and that case is treated as a duplicate, not an error.
- **Alarm hysteresis.** An alarm opens at the limit and clears 2 °C below it, so a temperature hovering at 85.0 does not flood the list. A partial unique index allows only one open alarm per machine and level.
- **One ordered processor.** The MQTT callback only parses and enqueues into a bounded queue (1000). A single background worker stores messages in arrival order. When the queue is full, the consumer waits, which slows MQTT acknowledgements, and the broker holds the backlog.
- **Known limit.** A message is acknowledged to the broker once it is in the in-memory queue. If the API process crashes before it writes to the database, those few messages are lost. Acknowledging only after the write would close that gap, at the cost of throughput. That is acceptable for a monitoring demo and is the first thing to change for billing-grade counts.
- **Development-only broker settings.** Mosquitto accepts anonymous clients on port 1883 for local use. Production needs TLS on 8883, per-device credentials, and ACLs that restrict each device to its own topic.

## Project layout

```text
mini-factory-iot/
├── infrastructure/          docker-compose.yml, mosquitto.conf, .env.example
├── backend/
│   ├── src/
│   │   ├── MiniFactoryIoT.Domain/          Machine, MachineAlarm, AlarmRules (no dependencies)
│   │   ├── MiniFactoryIoT.Application/     ProcessTelemetry, validator, queue, ITelemetrySource
│   │   ├── MiniFactoryIoT.Infrastructure/  MQTT source, EF Core, background workers, health checks
│   │   └── MiniFactoryIoT.Api/             REST endpoints, SignalR hub, Program.cs
│   └── tests/               unit and integration tests
├── simulator/               the conveyor belt that publishes over MQTT
├── frontend/                React dashboard
├── scripts/                 publish-sample.sh / .ps1, GIF recorder
└── docs/                    architecture, real-device integration, media
```

The commit history follows the build order, one stage per commit (infrastructure, backend skeleton, MQTT consumer, validation and storage, SignalR, simulator, dashboard, tests, real-device preparation), so you can follow how it was put together.
