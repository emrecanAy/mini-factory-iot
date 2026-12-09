import { CartesianGrid, Line, LineChart, ReferenceArea, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { CRITICAL_CELSIUS, WARNING_CELSIUS, type TelemetryView } from '../api/types';
import { formatTime } from '../format';

const Y_MIN = 40;
const Y_MAX = 105;

/** A trend in the style of a plant HMI: grey line, limits drawn in, colour only above the limits. */
export function TemperatureChart({ telemetry }: { telemetry: TelemetryView[] }) {
  const points = telemetry.map((t) => ({ time: formatTime(t.deviceTimestampUtc), temperature: t.temperatureCelsius }));
  return (
    <section className="panel chart" aria-label="Temperature trend">
      <header className="panel__head">
        <h3>Motor temperature, last {telemetry.length} readings</h3>
        <span className="legend">
          <i className="legend__warning" /> Warning {WARNING_CELSIUS} °C <i className="legend__critical" /> Critical {CRITICAL_CELSIUS} °C
        </span>
      </header>
      {points.length === 0 ? (
        <p className="empty">Waiting for the first reading. Start the simulator.</p>
      ) : (
        <div className="chart__plot">
          <ResponsiveContainer width="100%" height="100%">
            <LineChart data={points} margin={{ top: 8, right: 16, bottom: 0, left: -8 }}>
              <ReferenceArea y1={WARNING_CELSIUS} y2={CRITICAL_CELSIUS} fill="var(--warning)" fillOpacity={0.08} />
              <ReferenceArea y1={CRITICAL_CELSIUS} y2={Y_MAX} fill="var(--critical)" fillOpacity={0.08} />
              <CartesianGrid stroke="var(--grid)" vertical={false} />
              <XAxis dataKey="time" tick={{ fontSize: 11, fill: 'var(--muted)' }} minTickGap={48} tickLine={false} />
              <YAxis domain={[Y_MIN, Y_MAX]} ticks={[45, 55, 65, 75, 85, 95, 105]} tick={{ fontSize: 11, fill: 'var(--muted)' }} tickLine={false} axisLine={false} unit="°" />
              <ReferenceLine y={WARNING_CELSIUS} stroke="var(--warning)" strokeDasharray="5 4" />
              <ReferenceLine y={CRITICAL_CELSIUS} stroke="var(--critical)" strokeDasharray="5 4" />
              <Tooltip formatter={(value) => [`${Number(value).toFixed(1)} °C`, 'Temperature']} />
              <Line type="monotone" dataKey="temperature" stroke="var(--trend)" strokeWidth={2} dot={false} isAnimationActive={false} />
            </LineChart>
          </ResponsiveContainer>
        </div>
      )}
    </section>
  );
}
