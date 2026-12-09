import type { TelemetryView } from '../api/types';
import { formatCelsius, formatCount, formatTime } from '../format';
import { levelOf } from './levels';

const ROWS = 10;

export function TelemetryTable({ telemetry }: { telemetry: TelemetryView[] }) {
  const latest = [...telemetry].reverse().slice(0, ROWS);
  return (
    <section className="panel" aria-label="Recent telemetry">
      <header className="panel__head">
        <h3>Recent telemetry</h3>
        <span className="muted">Device time is when it was measured; received is when the server got it.</span>
      </header>
      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Device time</th>
              <th>Received</th>
              <th className="num">Temp °C</th>
              <th>State</th>
              <th className="num">Produced</th>
              <th>Source</th>
            </tr>
          </thead>
          <tbody>
            {latest.map((t) => (
              <tr key={t.messageId}>
                <td>{formatTime(t.deviceTimestampUtc)}</td>
                <td className="muted">{formatTime(t.receivedAtUtc)}</td>
                <td className={`num level--${levelOf(t.temperatureCelsius)}`}>{formatCelsius(t.temperatureCelsius)}</td>
                <td>{t.isRunning ? 'Running' : 'Stopped'}</td>
                <td className="num">{formatCount(t.totalProduced)}</td>
                <td className="muted">{t.source}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}
