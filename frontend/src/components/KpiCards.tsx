import type { MachineView } from '../api/types';
import { formatCelsius, formatCount } from '../format';
import { levelOf } from './levels';

export function KpiCards({ machine, online = true }: { machine: MachineView; online?: boolean }) {
  const level = levelOf(machine.temperatureCelsius);
  const running = machine.isRunning;
  return (
    <section className="kpis" aria-label="Key figures">
      <article className={`kpi kpi--${level}`} aria-label="Motor temperature">
        <h3>Motor temperature</h3>
        <p className="kpi__value">
          {formatCelsius(machine.temperatureCelsius)}
          <span className="kpi__unit">°C</span>
        </p>
        <p className="kpi__note">
          {!online ? 'Last known value' : level === 'normal' ? 'Within limits' : level === 'warning' ? 'Above 85 °C' : 'Above 95 °C'}
        </p>
      </article>
      <article className="kpi" aria-label="Machine state">
        <h3>State</h3>
        <p className="kpi__value kpi__value--word">{running == null ? '—' : running ? 'Running' : 'Stopped'}</p>
        <p className="kpi__note">
          {running == null ? 'No data yet' : !online ? 'Last known state' : running ? 'Belt moving' : 'Counter paused'}
        </p>
      </article>
      <article className="kpi" aria-label="Produced">
        <h3>Produced</h3>
        <p className="kpi__value">{formatCount(machine.totalProduced)}</p>
        <p className="kpi__note">Items since the counter started</p>
      </article>
      <article className={`kpi ${machine.openAlarmCount > 0 ? 'kpi--warning' : ''}`} aria-label="Open alarms">
        <h3>Open alarms</h3>
        <p className="kpi__value">{machine.openAlarmCount}</p>
        <p className="kpi__note">{machine.openAlarmCount === 0 ? 'Nothing to act on' : 'See the alarm list'}</p>
      </article>
    </section>
  );
}
