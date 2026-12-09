import { CRITICAL_CELSIUS, WARNING_CELSIUS, type AlarmSeverity } from '../api/types';

export type Level = 'normal' | 'warning' | 'critical';

export function levelOf(temperature: number | null | undefined): Level {
  if (temperature == null) return 'normal';
  if (temperature >= CRITICAL_CELSIUS) return 'critical';
  return temperature >= WARNING_CELSIUS ? 'warning' : 'normal';
}

export const severityLevel = (severity: AlarmSeverity): Level => (severity === 'Critical' ? 'critical' : 'warning');
