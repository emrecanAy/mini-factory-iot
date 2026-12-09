import type { AlarmView } from '../api/types';
import { formatTime } from '../format';
import { severityLevel } from './levels';

/**
 * The one place where colour is loud. Following high-performance HMI practice, the screen stays
 * grey while everything is normal, so an alarm is impossible to miss.
 */
export function AlarmLine({ alarms }: { alarms: AlarmView[] }) {
  const open = alarms.filter((a) => a.status === 'Open');
  if (open.length === 0) return null;
  const top = open.find((a) => a.severity === 'Critical') ?? open[0]!;
  return (
    <div className={`alarm-line alarm-line--${severityLevel(top.severity)}`} role="alert">
      <strong>{top.severity}</strong>
      <span>{top.message}</span>
      <time>{formatTime(top.createdAtUtc)}</time>
      {open.length > 1 && <span className="alarm-line__more">+{open.length - 1} more open</span>}
    </div>
  );
}
