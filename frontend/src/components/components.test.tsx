import { render, screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { alarm, machine } from '../test/fixtures';
import { AlarmLine } from './AlarmLine';
import { AlarmList } from './AlarmList';
import { KpiCards } from './KpiCards';
import { StatusHeader } from './StatusHeader';

describe('KpiCards', () => {
  it('shows the machine values', () => {
    render(<KpiCards machine={machine({ temperatureCelsius: 78.4, totalProduced: 1250, isRunning: true })} />);

    expect(within(screen.getByLabelText('Motor temperature')).getByText('78.4')).toBeInTheDocument();
    expect(within(screen.getByLabelText('Produced')).getByText('1,250')).toBeInTheDocument();
    expect(within(screen.getByLabelText('Machine state')).getByText('Running')).toBeInTheDocument();
  });

  it.each([
    [80, 'kpi--normal'],
    [85, 'kpi--warning'],
    [96.3, 'kpi--critical'],
  ])('marks %s °C as %s', (temperature, expectedClass) => {
    render(<KpiCards machine={machine({ temperatureCelsius: temperature })} />);

    expect(screen.getByLabelText('Motor temperature')).toHaveClass(expectedClass);
  });

  it('shows a stopped machine', () => {
    render(<KpiCards machine={machine({ isRunning: false })} />);

    expect(within(screen.getByLabelText('Machine state')).getByText('Stopped')).toBeInTheDocument();
  });
});

describe('alarms', () => {
  it('labels each alarm with its severity and colours open ones', () => {
    render(
      <AlarmList
        alarms={[
          alarm({ id: 2, severity: 'Critical', message: 'Critical: 97 °C' }),
          alarm({ id: 1, severity: 'Warning', status: 'Resolved', resolvedAtUtc: '2026-12-09T10:35:00Z' }),
        ]}
      />,
    );

    const [critical, resolved] = screen.getAllByRole('listitem');
    expect(critical).toHaveClass('alarm--critical');
    expect(within(critical!).getByText('Critical')).toBeInTheDocument();
    expect(resolved).toHaveClass('alarm--resolved');
    expect(within(resolved!).getByText(/resolved/)).toBeInTheDocument();
  });

  it('puts the most severe open alarm in the alarm line', () => {
    render(<AlarmLine alarms={[alarm({ id: 1 }), alarm({ id: 2, severity: 'Critical', message: 'Critical: 97 °C' })]} />);

    const line = screen.getByRole('alert');
    expect(line).toHaveClass('alarm-line--critical');
    expect(line).toHaveTextContent('Critical: 97 °C');
    expect(line).toHaveTextContent('+1 more open');
  });

  it('shows no alarm line when nothing is open', () => {
    render(<AlarmLine alarms={[alarm({ status: 'Resolved' })]} />);

    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});

describe('StatusHeader', () => {
  it('says when the live connection is lost', () => {
    render(<StatusHeader feed="disconnected" />);

    expect(screen.getByRole('status')).toHaveTextContent('Disconnected');
  });

  it('says that the data is simulated', () => {
    render(<StatusHeader feed="live" />);

    expect(screen.getByText(/simulated machine data/)).toBeInTheDocument();
  });
});
