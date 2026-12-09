import type { MachineSnapshot } from '../api/client';
import type { AlarmView, MachineView, TelemetryUpdate, TelemetryView } from '../api/types';
import { OFFLINE_AFTER_MS } from '../api/types';
import type { FeedStatus } from '../realtime/machineFeed';

export const CHART_POINTS = 50;
const MAX_ALARMS = 20;

export interface DashboardState {
  machine: MachineView | null;
  /** Oldest first, at most CHART_POINTS. */
  telemetry: TelemetryView[];
  /** Newest first. */
  alarms: AlarmView[];
  feed: FeedStatus;
  loadError: string | null;
  /** Browser time when we last heard from the machine; avoids comparing two different clocks. */
  lastHeardAt: number | null;
}

export type DashboardAction =
  | { type: 'loaded'; snapshot: MachineSnapshot; now: number }
  | { type: 'loadFailed'; error: string }
  | { type: 'telemetry'; update: TelemetryUpdate; now: number }
  | { type: 'alarmCreated'; alarm: AlarmView }
  | { type: 'alarmResolved'; alarm: AlarmView }
  | { type: 'feed'; status: FeedStatus };

export const initialState: DashboardState = {
  machine: null,
  telemetry: [],
  alarms: [],
  feed: 'connecting',
  loadError: null,
  lastHeardAt: null,
};

const byDeviceTime = (a: TelemetryView, b: TelemetryView) => a.deviceTimestampUtc.localeCompare(b.deviceTimestampUtc);

function mergeTelemetry(current: TelemetryView[], incoming: TelemetryView[]): TelemetryView[] {
  const byId = new Map(current.map((t) => [t.messageId, t]));
  for (const t of incoming) byId.set(t.messageId, t);
  return [...byId.values()].sort(byDeviceTime).slice(-CHART_POINTS);
}

function upsertAlarm(alarms: AlarmView[], alarm: AlarmView): AlarmView[] {
  const rest = alarms.filter((a) => a.id !== alarm.id);
  return [alarm, ...rest].sort((a, b) => b.createdAtUtc.localeCompare(a.createdAtUtc)).slice(0, MAX_ALARMS);
}

export function dashboardReducer(state: DashboardState, action: DashboardAction): DashboardState {
  switch (action.type) {
    case 'loaded': {
      const { machine, telemetry, alarms } = action.snapshot;
      return {
        ...state,
        machine,
        telemetry: mergeTelemetry([], telemetry),
        alarms,
        loadError: null,
        lastHeardAt: machine.connectionStatus === 'Online' ? action.now : null,
      };
    }
    case 'loadFailed':
      return { ...state, loadError: action.error };
    case 'telemetry':
      return {
        ...state,
        machine: action.update.machine,
        telemetry: mergeTelemetry(state.telemetry, [action.update.telemetry]),
        lastHeardAt: action.now,
      };
    case 'alarmCreated':
    case 'alarmResolved':
      return { ...state, alarms: upsertAlarm(state.alarms, action.alarm) };
    case 'feed':
      return { ...state, feed: action.status };
  }
}

/** Online if the last reading is younger than the offline window. A guess, not a link check. */
export function isOnline(state: DashboardState, now: number): boolean {
  return state.lastHeardAt !== null && now - state.lastHeardAt <= OFFLINE_AFTER_MS;
}
