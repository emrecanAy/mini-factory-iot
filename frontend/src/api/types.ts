/** Shapes returned by the ASP.NET Core API (camelCase JSON). */

export type ConnectionStatus = 'Online' | 'Offline';

export interface MachineView {
  machineId: string;
  name: string;
  location: string;
  isRunning: boolean | null;
  temperatureCelsius: number | null;
  totalProduced: number | null;
  lastSeenUtc: string | null;
  lastReceivedUtc: string | null;
  connectionStatus: ConnectionStatus;
  openAlarmCount: number;
}

export interface TelemetryView {
  messageId: string;
  machineId: string;
  deviceTimestampUtc: string;
  receivedAtUtc: string;
  temperatureCelsius: number;
  isRunning: boolean;
  totalProduced: number;
  source: string;
}

export type AlarmSeverity = 'Warning' | 'Critical';

export interface AlarmView {
  id: number;
  machineId: string;
  severity: AlarmSeverity;
  status: 'Open' | 'Resolved';
  message: string;
  temperatureCelsius: number;
  createdAtUtc: string;
  resolvedAtUtc: string | null;
}

export interface TelemetryUpdate {
  machine: MachineView;
  telemetry: TelemetryView;
}

/** Demo thresholds; the API uses the same values from its configuration. */
export const WARNING_CELSIUS = 85;
export const CRITICAL_CELSIUS = 95;
export const OFFLINE_AFTER_MS = 10_000;
