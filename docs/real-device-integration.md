# Connecting a real machine

Today the data comes from a simulator. This page explains what changes, and what does not, when a real conveyor belt with a real PLC takes its place. Nothing here has been tested against hardware. It is the preparation for doing that safely.

## What stays the same

Everything after the device boundary:

```text
            ┌─────────────── replaceable ───────────────┐   ┌──────────── unchanged ────────────┐
 sensor ─► PLC ─► [gateway] ─► MQTT ─► MqttTelemetrySource ─►  TelemetryMessage ─► ProcessTelemetry
                       or          OPC UA ─► OpcUaTelemetrySource ─►      (validate, dedupe, state,
                       or      Modbus TCP ─► ModbusTcpTelemetrySource ─►   alarms, store, SignalR)
```

- **Application** (`ProcessTelemetry`, `TelemetryValidator`, alarm rules) only sees the normalized `TelemetryMessage`. It does not reference MQTTnet, and it will not reference an OPC UA or Modbus library either.
- **Protocol code** lives in `MiniFactoryIoT.Infrastructure`, behind `ITelemetrySource`.
- **Every source produces the same contract**: `messageId`, `machineId`, `timestampUtc`, `temperatureCelsius`, `isRunning`, `totalProduced`, `source`.

## Three ways in, from least to most code

### A. A gateway publishes our JSON over MQTT (no code change)

Many industrial gateways (and Node-RED, or a small edge script) can read PLC tags and publish JSON over MQTT. Configure the gateway to publish to `factory/{line}/{machine}/telemetry` in the [message format](../README.md#11-message-format), and the existing API handles it. This is the recommended first step.

### B. A gateway publishes its own MQTT format (small code change)

If the gateway's JSON looks different (for example Sparkplug B, or `{"tag":"Motor.Temp","v":78.4,"ts":...}`), add a parser next to `TelemetryPayloadParser` that maps it to `TelemetryMessage`. Subscribe to its topics with a second `MqttTelemetrySource` registration, or a new source class. The use case does not change.

### C. The API reads the PLC directly (new source)

Write a class in Infrastructure, for example:

```csharp
public sealed class OpcUaTelemetrySource(TelemetryQueue queue, TimeProvider time, /* options, OPC UA client */)
    : ITelemetrySource
{
    public string Name => "opcua";
    public bool IsConnected { get; private set; }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // 1. Connect to opc.tcp://plc:4840 with a certificate, retry with backoff.
        // 2. Subscribe to the temperature, running and counter nodes.
        // 3. On each change, build a TelemetryMessage:
        //      messageId     = a stable id, e.g. "{machineId}:{sourceTimestamp:o}" so retries dedupe
        //      timestampUtc  = the node's SourceTimestamp (UTC)
        //      source        = "opcua"
        // 4. await queue.EnqueueAsync(new IncomingTelemetry(message, time.GetUtcNow(), Name), cancellationToken);
    }
}
```

Register it in `Infrastructure/DependencyInjection.cs` next to the MQTT source. `TelemetrySourceHost` starts it, and the health check reports its connection. A Modbus TCP source is the same idea: poll the holding registers on a timer and convert raw register values with the scale and unit from the register map.

## Questions to answer before connecting

Ask the maintenance or automation team. Each answer decides something in the design.

| # | Question | Why it matters | Where it lands in this project |
| --- | --- | --- | --- |
| 1 | **Is there a sensor on the machine?** Which one (PT100, thermocouple, motor drive reporting its own temperature)? | No sensor means hardware work first, done by an electrician. The sensor type sets accuracy and range. | Validation range, alarm thresholds. |
| 2 | **Is the sensor wired to a PLC?** | If yes, read from the PLC and never tap the sensor directly. If no, a standalone IoT sensor or an edge device is needed. | Which path above (A, B or C). |
| 3 | **What is the PLC make and model?** (Siemens S7-1200/1500, Allen-Bradley, Mitsubishi, Omron, Delta …) | It determines which protocols and gateways are available, and whether firmware or licences are needed. | Choice of source class or gateway. |
| 4 | **Which protocols does it support?** | OPC UA, Modbus TCP, EtherNet/IP, Profinet and S7 each need a different client. | Path B or C and its library. |
| 5 | **Is an OPC UA server available and enabled?** | Often the cleanest option: named nodes, source timestamps, subscriptions, certificate security. It may need enabling in the PLC project. | `OpcUaTelemetrySource`. |
| 6 | **Is there a Modbus TCP register map?** | Modbus has no names, only numbered registers. Without the map (address, data type, scale, unit) the numbers are meaningless. | `ModbusTcpTelemetrySource` configuration. |
| 7 | **Is there an MQTT gateway?** Can it shape the JSON and topic? | If it can publish our format, the project works as is (path A). | Mosquitto config, topic naming. |
| 8 | **What are the units and valid ranges?** Is the temperature in °C, °F, or raw counts ×10? Does the counter wrap at 65535? | Wrong scaling looks like a valid number. Counter wrap looks like a production drop. | `TelemetryOptions` ranges, conversion in the source, counter handling. |
| 9 | **Where is the timestamp made: device, PLC or gateway?** Is that clock synced (NTP)? | The device time orders readings and spots late messages. An unsynced clock breaks both. | `timestampUtc`, `MaxClockSkewSeconds`. |
| 10 | **When the network drops, does the gateway buffer data and resend it?** How much, and in order? | Buffered data arrives late and in bursts. The API already stores late readings without changing current state, but the queue and alarm behaviour should be checked against a real burst. | Queue capacity, late-message handling, `messageId` stability across resends. |

Also useful to know: the sampling rate the machine can give, how machines and lines are named on site (for `machineId` and the topic), and who owns the PLC program.

## Safety and security

These are requirements, not suggestions.

- **Qualified people do the physical work.** Sensors are mounted and wired only by authorized automation or electrical staff, following the site's lockout/tagout rules.
- **Read-only first.** The first real integration only reads. No writes to PLC tags or registers, no remote start or stop. With OPC UA, use an account that has read rights only. With Modbus, only read functions (03/04).
- **This app is not a safety system.** It never replaces the PLC's safety functions, interlocks or the emergency stop. A dashboard alarm is information for people. Protection has to happen in the machine's own safety chain.
- **Secure the broker.** Production MQTT uses TLS (port 8883), a username and password or a client certificate per device, and ACLs so each device can publish only to its own topic. Anonymous access on 1883 (`mosquitto.conf` here) is for local development only.
- **Check identity on every message.** The API already rejects messages whose topic machine does not match `machineId`, and machines that are not registered. With per-device credentials, also check that the authenticated client matches the topic. Broker ACLs can do this.
- **Separate the networks.** The PLC network (OT) should not be reachable from the office network or the internet. Put the gateway in between, ideally in its own zone, so the outside only talks to the gateway.
- **Keep secrets out of git.** Broker passwords, certificates and connection strings go in environment variables or a secret store, as `infrastructure/.env` does today.

## Checklist for the first real run

1. Answers to the ten questions above, written down.
2. Path chosen (A, B or C) and agreed with the automation team.
3. A test with recorded or mirrored data before touching the live machine.
4. Read-only account or ACL confirmed.
5. Broker with TLS and per-device credentials.
6. Machine registered in `machines` with the site's id. Topic naming agreed.
7. Units and ranges set in `TelemetryOptions`. Alarm thresholds confirmed by the people who run the machine, not taken from this demo.
8. Watch the first hours side by side with the machine's own HMI and compare the values.
