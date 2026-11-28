import { useSyncExternalStore } from 'react';
import { syncAvailable, syncNow, syncOverview, type SyncOutcome, type SyncStatus } from './syncApi';

/** The one place that remembers what sync last reported, shared by the banner and Settings. */
export type SyncView = {
  status?: SyncStatus; running: boolean; error: string;
  conflict?: { reason: string; versions: NonNullable<SyncOutcome['versions']> };
};

let view: SyncView = { running: false, error: '' };
const listeners = new Set<() => void>();
const appliedListeners = new Set<() => void>();
const set = (next: Partial<SyncView>) => { view = { ...view, ...next }; listeners.forEach(l => l()); };
const message = (e: unknown) => (e instanceof Error ? e.message : String(e));

export const useSync = () => useSyncExternalStore(l => { listeners.add(l); return () => { listeners.delete(l); }; }, () => view);
/** Called after Drive's version replaced the collection, so screens reload. */
export const onApplied = (handle: () => void) => { appliedListeners.add(handle); return () => { appliedListeners.delete(handle); }; };
export const resetSync = () => set({ status: undefined, running: false, error: '', conflict: undefined });
export const autoSync = () => localStorage.getItem('atlas.sync.auto') !== 'off';
export const setAutoSync = (on: boolean) => { localStorage.setItem('atlas.sync.auto', on ? 'on' : 'off'); set({}); };

export async function loadSync() {
  if (!syncAvailable()) return;
  try { set({ status: await syncOverview() }); } catch (e) { set({ error: message(e) }); }
}

/** Runs one account action and shows its result; used for connect, disconnect and the client file. */
export async function changeSync(action: () => Promise<SyncStatus>) {
  set({ running: true, error: '', conflict: undefined });
  try { set({ status: await action() }); } catch (e) { set({ error: message(e) }); } finally { set({ running: false }); }
}

/** Success is reported only from the shell's reply, after Drive and the host confirmed it. */
export async function runSync(options: { claim?: boolean; resolve?: string } = {}) {
  if (view.running) return;
  set({ running: true, error: '' });
  try {
    const outcome = await syncNow(options);
    set({
      status: outcome.status,
      conflict: outcome.result === 'conflict' ? { reason: outcome.reason ?? '', versions: outcome.versions ?? [] } : undefined,
    });
    if (outcome.result === 'downloaded') appliedListeners.forEach(l => l());
  } catch (e) {
    set({ error: message(e) });
    // An interrupted round may still have changed things.
    await syncOverview().then(status => set({ status }), () => {});
  } finally { set({ running: false }); }
}
