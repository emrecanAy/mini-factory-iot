import { act, render, screen, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { alarm, FakeFeed, machine, reading, snapshot } from '../test/fixtures';
import { Dashboard } from './Dashboard';

afterEach(() => vi.useRealTimers());

async function renderDashboard(feed = new FakeFeed(), load = vi.fn().mockResolvedValue(snapshot())) {
  render(<Dashboard machineId="CONVEYOR-001" feed={feed} load={load} />);
  await screen.findByText('Conveyor Belt 1');
  return { feed, load };
}

describe('Dashboard', () => {
  it('loads the machine over REST before going live', async () => {
    const { load, feed } = await renderDashboard();

    expect(load).toHaveBeenCalledWith('CONVEYOR-001', expect.any(AbortSignal));
    expect(feed.handlers).not.toBeNull();
    expect(screen.getByRole('status')).toHaveTextContent('Live');
  });

  it('updates the figures when a SignalR update arrives', async () => {
    const { feed } = await renderDashboard();

    act(() =>
      feed.handlers!.onTelemetry({
        machine: machine({ temperatureCelsius: 81.2, totalProduced: 1300 }),
        telemetry: reading({ temperatureCelsius: 81.2, totalProduced: 1300, deviceTimestampUtc: '2026-12-09T10:30:02Z' }),
      }),
    );

    expect(within(screen.getByLabelText('Motor temperature')).getByText('81.2')).toBeInTheDocument();
    expect(within(screen.getByLabelText('Produced')).getByText('1,300')).toBeInTheDocument();
  });

  it('shows a new alarm the moment it is raised', async () => {
    const { feed } = await renderDashboard();

    act(() => feed.handlers!.onAlarmCreated(alarm({ severity: 'Critical', message: 'Critical: motor temperature 97.0 °C' })));

    expect(screen.getByRole('alert')).toHaveTextContent('Critical: motor temperature 97.0 °C');
  });

  it('shows when the live connection drops', async () => {
    const { feed } = await renderDashboard();

    act(() => feed.handlers!.onStatus('reconnecting'));

    expect(screen.getByRole('status')).toHaveTextContent('Reconnecting');
  });

  it('marks the machine offline when no data arrives for ten seconds', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    await renderDashboard();
    expect(screen.getByText('Online')).toBeInTheDocument();

    await act(() => vi.advanceTimersByTimeAsync(11_000));

    expect(screen.getByText('Offline')).toBeInTheDocument();
    expect(screen.getByText('Last known state')).toBeInTheDocument();
  });

  it('explains when the API cannot be reached', async () => {
    render(<Dashboard machineId="CONVEYOR-001" feed={new FakeFeed()} load={vi.fn().mockRejectedValue(new Error('Failed to fetch'))} />);

    expect(await screen.findByText('Cannot reach the API')).toBeInTheDocument();
  });
});
