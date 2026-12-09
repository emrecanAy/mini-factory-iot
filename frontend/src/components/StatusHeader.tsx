import type { FeedStatus } from '../realtime/machineFeed';

const FEED_LABEL: Record<FeedStatus, string> = {
  connecting: 'Connecting…',
  live: 'Live',
  reconnecting: 'Reconnecting…',
  disconnected: 'Disconnected',
};

export function StatusHeader({ feed }: { feed: FeedStatus }) {
  return (
    <header className="topbar">
      <div className="topbar__title">
        <h1>Mini Factory Monitor</h1>
        <span className="demo-tag" title="No real sensor or PLC is connected. A .NET simulator publishes the data.">
          Demo · simulated machine data
        </span>
      </div>
      <div className={`feed feed--${feed}`} role="status" aria-label={`Live connection: ${FEED_LABEL[feed]}`}>
        <span className="feed__dot" aria-hidden="true" />
        {FEED_LABEL[feed]}
      </div>
    </header>
  );
}
