import type { MachineSnapshot } from '../api/client';
import type { AlarmView, MachineView, TelemetryView } from '../api/types';
import type { FeedHandlers, MachineFeed } from '../realtime/machineFeed';

export const machine = (overrides: Partial<MachineView> = {}): MachineView => ({
  machineId: 'CONVEYOR-001',
  name: 'Conveyor Belt 1',
  location: 'Line 1',
  isRunning: true,
  temperatureCelsius: 78.4,
  totalProduced: 1250,
  lastSeenUtc: '2026-12-09T10:30:00Z',
  lastReceivedUtc: '2026-12-09T10:30:00.120Z',
  connectionStatus: 'Online',
  openAlarmCount: 0,
  ...overrides,
});

export const reading = (overrides: Partial<TelemetryView> = {}): TelemetryView => ({
  messageId: crypto.randomUUID(),
  machineId: 'CONVEYOR-001',
  deviceTimestampUtc: '2026-12-09T10:30:00Z',
  receivedAtUtc: '2026-12-09T10:30:00.120Z',
  temperatureCelsius: 78.4,
  isRunning: true,
  totalProduced: 1250,
  source: 'simulator',
  ...overrides,
});

export const alarm = (overrides: Partial<AlarmView> = {}): AlarmView => ({
  id: 1,
  machineId: 'CONVEYOR-001',
  severity: 'Warning',
  status: 'Open',
  message: 'Warning: motor temperature 88.0 °C reached the 85 °C limit.',
  temperatureCelsius: 88,
  createdAtUtc: '2026-12-09T10:31:00Z',
  resolvedAtUtc: null,
  ...overrides,
});

export const snapshot = (overrides: Partial<MachineSnapshot> = {}): MachineSnapshot => ({
  machine: machine(),
  telemetry: [reading()],
  alarms: [],
  ...overrides,
});

/** A feed the test drives by hand, standing in for SignalR. */
export class FakeFeed implements MachineFeed {
  handlers: FeedHandlers | null = null;

  async start(_machineId: string, handlers: FeedHandlers) {
    this.handlers = handlers;
    handlers.onStatus('live');
  }

  async stop() {
    this.handlers = null;
  }
}
