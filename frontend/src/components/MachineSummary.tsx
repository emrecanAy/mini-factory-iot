import type { MachineView } from '../api/types';
import { formatAge, formatTime } from '../format';

interface Props {
  machine: MachineView;
  online: boolean;
  lastHeardAt: number | null;
  now: number;
}

export function MachineSummary({ machine, online, lastHeardAt, now }: Props) {
  return (
    <section className="machine" aria-label="Machine">
      <div>
        <h2>{machine.name}</h2>
        <p className="machine__meta">
          {machine.machineId} · {machine.location}
        </p>
      </div>
      <div className="machine__link">
        <span className={`pill ${online ? 'pill--online' : 'pill--offline'}`}>{online ? 'Online' : 'Offline'}</span>
        <p>
          Last data {formatTime(machine.lastSeenUtc)}
          {lastHeardAt !== null && <span className="muted"> · {formatAge(now - lastHeardAt)}</span>}
        </p>
      </div>
    </section>
  );
}
