import type { AlarmView, MachineView, TelemetryView } from './types';

export const API_URL = (import.meta.env.VITE_API_URL ?? 'http://localhost:5080').replace(/\/$/, '');

async function get<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(`${API_URL}${path}`, { signal });
  if (!response.ok) {
    throw new Error(`GET ${path} failed with ${response.status}`);
  }
  return (await response.json()) as T;
}

export interface MachineSnapshot {
  machine: MachineView;
  telemetry: TelemetryView[];
  alarms: AlarmView[];
}

/** Everything the dashboard shows, in one go: state, recent history and alarms. */
export async function loadSnapshot(machineId: string, signal?: AbortSignal): Promise<MachineSnapshot> {
  const id = encodeURIComponent(machineId);
  const [machine, telemetry, alarms] = await Promise.all([
    get<MachineView>(`/api/machines/${id}`, signal),
    get<TelemetryView[]>(`/api/machines/${id}/telemetry?take=50`, signal),
    get<AlarmView[]>(`/api/machines/${id}/alarms?take=20`, signal),
  ]);
  return { machine, telemetry, alarms };
}
