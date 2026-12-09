import { AlarmLine } from '../components/AlarmLine';
import { AlarmList } from '../components/AlarmList';
import { KpiCards } from '../components/KpiCards';
import { MachineSummary } from '../components/MachineSummary';
import { StatusHeader } from '../components/StatusHeader';
import { TemperatureChart } from '../components/TemperatureChart';
import { TelemetryTable } from '../components/TelemetryTable';
import type { MachineFeed } from '../realtime/machineFeed';
import { isOnline } from './state';
import { useMachineDashboard, type SnapshotLoader } from './useMachineDashboard';

interface Props {
  machineId: string;
  feed: MachineFeed;
  load?: SnapshotLoader;
}

export function Dashboard({ machineId, feed, load }: Props) {
  const { state, now } = useMachineDashboard(machineId, feed, load);
  const { machine } = state;

  return (
    <div className="shell">
      <StatusHeader feed={state.feed} />
      <main>
        {!machine ? (
          <section className="panel empty-state">
            {state.loadError ? (
              <>
                <h2>Cannot reach the API</h2>
                <p>{state.loadError}. Is the backend running on port 5080? Retrying every 5 seconds.</p>
              </>
            ) : (
              <p>Loading {machineId}…</p>
            )}
          </section>
        ) : (
          <>
            <AlarmLine alarms={state.alarms} />
            <MachineSummary machine={machine} online={isOnline(state, now)} lastHeardAt={state.lastHeardAt} now={now} />
            <KpiCards machine={machine} online={isOnline(state, now)} />
            <div className="grid">
              <TemperatureChart telemetry={state.telemetry} />
              <AlarmList alarms={state.alarms} />
            </div>
            <TelemetryTable telemetry={state.telemetry} />
          </>
        )}
      </main>
    </div>
  );
}
