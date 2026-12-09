import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from '@microsoft/signalr';
import { API_URL } from '../api/client';
import type { AlarmView, TelemetryUpdate } from '../api/types';

export type FeedStatus = 'connecting' | 'live' | 'reconnecting' | 'disconnected';

export interface FeedHandlers {
  onTelemetry: (update: TelemetryUpdate) => void;
  onAlarmCreated: (alarm: AlarmView) => void;
  onAlarmResolved: (alarm: AlarmView) => void;
  onStatus: (status: FeedStatus) => void;
  /** Called after a reconnect, so missed messages can be fetched over REST. */
  onResync: () => void;
}

/** The live connection, behind an interface so tests can drive the dashboard without a server. */
export interface MachineFeed {
  start(machineId: string, handlers: FeedHandlers): Promise<void>;
  stop(): Promise<void>;
}

export class SignalRMachineFeed implements MachineFeed {
  private connection: HubConnection | null = null;
  private retryTimer: ReturnType<typeof setTimeout> | null = null;
  private stopped = false;
  private hasConnected = false;

  async start(machineId: string, handlers: FeedHandlers): Promise<void> {
    this.stopped = false;
    const connection = new HubConnectionBuilder()
      .withUrl(`${API_URL}/hubs/machines`)
      // Retries after 0, 2, 5 and 10 seconds, then every 10 seconds.
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: (ctx) => [0, 2000, 5000, 10000][ctx.previousRetryCount] ?? 10000 })
      .configureLogging(LogLevel.Warning)
      .build();
    this.connection = connection;

    connection.on('TelemetryUpdated', handlers.onTelemetry);
    connection.on('AlarmCreated', handlers.onAlarmCreated);
    connection.on('AlarmResolved', handlers.onAlarmResolved);
    connection.onreconnecting(() => handlers.onStatus('reconnecting'));
    connection.onreconnected(async () => {
      // Group membership is per connection: join again after every reconnect.
      await connection.invoke('JoinMachine', machineId);
      handlers.onStatus('live');
      handlers.onResync();
    });
    connection.onclose(() => {
      handlers.onStatus('disconnected');
      this.scheduleRetry(machineId, handlers);
    });

    await this.connect(machineId, handlers);
  }

  async stop(): Promise<void> {
    this.stopped = true;
    if (this.retryTimer) clearTimeout(this.retryTimer);
    await this.connection?.stop();
  }

  private async connect(machineId: string, handlers: FeedHandlers): Promise<void> {
    const connection = this.connection;
    if (!connection || this.stopped || connection.state !== HubConnectionState.Disconnected) return;
    handlers.onStatus('connecting');
    try {
      await connection.start();
      await connection.invoke('JoinMachine', machineId);
      handlers.onStatus('live');
      // The first load came over REST just before; after a later connect, catch up on what was missed.
      if (this.hasConnected) handlers.onResync();
      this.hasConnected = true;
    } catch {
      handlers.onStatus('disconnected');
      this.scheduleRetry(machineId, handlers);
    }
  }

  /** Automatic reconnect only covers drops after a successful start; this covers the API being down at start. */
  private scheduleRetry(machineId: string, handlers: FeedHandlers) {
    if (this.stopped) return;
    if (this.retryTimer) clearTimeout(this.retryTimer);
    this.retryTimer = setTimeout(() => void this.connect(machineId, handlers), 5000);
  }
}
