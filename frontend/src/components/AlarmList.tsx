import type { AlarmView } from '../api/types';
import { formatTime } from '../format';
import { severityLevel } from './levels';

export function AlarmList({ alarms }: { alarms: AlarmView[] }) {
  return (
    <section className="panel alarms" aria-label="Recent alarms">
      <header className="panel__head">
        <h3>Recent alarms</h3>
      </header>
      {alarms.length === 0 ? (
        <p className="empty">No alarms. They appear at 85 °C (warning) and 95 °C (critical).</p>
      ) : (
        <ul>
          {alarms.map((alarm) => (
            <li key={alarm.id} className={`alarm alarm--${alarm.status === 'Open' ? severityLevel(alarm.severity) : 'resolved'}`}>
              <span className="alarm__badge">{alarm.severity}</span>
              <div>
                <p>{alarm.message}</p>
                <p className="muted">
                  Raised {formatTime(alarm.createdAtUtc)}
                  {alarm.resolvedAtUtc ? ` · resolved ${formatTime(alarm.resolvedAtUtc)}` : ' · open'}
                </p>
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
