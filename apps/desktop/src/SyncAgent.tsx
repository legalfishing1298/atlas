import { useEffect, useRef } from 'react';
import { syncAvailable } from './syncApi';
import { autoSync, loadSync, onApplied, runSync, useSync } from './syncStore';

const EVERY = 5 * 60_000;
const AFTER_A_CHANGE = 15_000;

/** Automatic sync (on start, on return, periodically and after changes) and the banner that reports it. */
export function SyncAgent({ changed, reload, open }: { changed: unknown; reload: () => void; open: () => void }) {
  const { status, conflict, error } = useSync();
  const latest = useRef(reload);
  latest.current = reload;
  const ready = !!(status?.connected && status.signedIn);

  useEffect(() => {
    void loadSync();
    return onApplied(() => latest.current());
  }, []);
  useEffect(() => {
    if (!ready) return;
    const sync = () => { if (autoSync()) void runSync(); };
    sync();
    const timer = window.setInterval(sync, EVERY);
    window.addEventListener('focus', sync);
    return () => { window.clearInterval(timer); window.removeEventListener('focus', sync); };
  }, [ready]);
  useEffect(() => {
    if (!ready) return;
    const timer = window.setTimeout(() => { if (autoSync()) void runSync(); }, AFTER_A_CHANGE);
    return () => window.clearTimeout(timer);
  }, [changed, ready]);

  if (!syncAvailable() || !status?.connected) return null;
  const text = conflict ? 'Google Drive and this device differ. Nothing was changed; choose which to keep.'
    : error ? `Sync did not finish: ${error}`
      : status.readOnly ? `Read-only here: “${status.mainDeviceName}” is the main device.`
        : '';
  if (!text) return null;
  return <p role="status" className={conflict || error ? 'error center' : 'muted center'}>
    {text} <button onClick={open}>Sync settings</button>
  </p>;
}
