import { useState } from 'react';
import { Dashboard } from './dashboard/Dashboard';
import { SignalRMachineFeed } from './realtime/machineFeed';

const MACHINE_ID = import.meta.env.VITE_MACHINE_ID ?? 'CONVEYOR-001';

export default function App() {
  const [feed] = useState(() => new SignalRMachineFeed());
  return <Dashboard machineId={MACHINE_ID} feed={feed} />;
}
