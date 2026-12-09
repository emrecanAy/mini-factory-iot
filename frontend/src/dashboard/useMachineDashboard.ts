import { useEffect, useReducer, useState } from 'react';
import { loadSnapshot, type MachineSnapshot } from '../api/client';
import type { MachineFeed } from '../realtime/machineFeed';
import { dashboardReducer, initialState } from './state';

export type SnapshotLoader = (machineId: string, signal?: AbortSignal) => Promise<MachineSnapshot>;

/**
 * Loads the history over REST first, then listens for live updates over SignalR. After a reconnect
 * it loads the history again, so readings sent while the connection was down still show up.
 */
export function useMachineDashboard(machineId: string, feed: MachineFeed, load: SnapshotLoader = loadSnapshot) {
  const [state, dispatch] = useReducer(dashboardReducer, initialState);
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    const tick = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(tick);
  }, []);

  useEffect(() => {
    const abort = new AbortController();
    let retry: ReturnType<typeof setTimeout> | undefined;

    const refresh = async (): Promise<boolean> => {
      try {
        const snapshot = await load(machineId, abort.signal);
        dispatch({ type: 'loaded', snapshot, now: Date.now() });
        return true;
      } catch (error) {
        if (abort.signal.aborted) return false;
        dispatch({ type: 'loadFailed', error: error instanceof Error ? error.message : String(error) });
        return false;
      }
    };

    const startFeed = () =>
      feed.start(machineId, {
        onTelemetry: (update) => dispatch({ type: 'telemetry', update, now: Date.now() }),
        onAlarmCreated: (alarm) => dispatch({ type: 'alarmCreated', alarm }),
        onAlarmResolved: (alarm) => dispatch({ type: 'alarmResolved', alarm }),
        onStatus: (status) => dispatch({ type: 'feed', status }),
        onResync: () => void refresh(),
      });

    const boot = async () => {
      if (await refresh()) {
        await startFeed();
      } else if (!abort.signal.aborted) {
        retry = setTimeout(() => void boot(), 5000);
      }
    };
    void boot();

    return () => {
      abort.abort();
      clearTimeout(retry);
      void feed.stop();
    };
  }, [machineId, feed, load]);

  return { state, now };
}
