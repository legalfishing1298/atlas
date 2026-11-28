import { invoke, isTauri } from '@tauri-apps/api/core';

/** Google Drive sync (docs/SYNC.md). Desktop only: the shell signs in and carries files; the host decides. */
export type SyncStatus = {
  connected: boolean; signedIn: boolean; clientChosen: boolean; builtInClient?: boolean; deviceName: string; readOnly: boolean; mainDevice: boolean;
  mainDeviceName: string | null; localChanges: boolean; lastSyncedAt: string | null; problem?: string;
};
export type SyncVersion = { id: string; writerName: string; createdAt: string };
export type SyncOutcome = {
  result: 'upToDate' | 'uploaded' | 'downloaded' | 'conflict'; reason?: string; versions?: SyncVersion[]; status: SyncStatus;
};

export const syncAvailable = () => isTauri();
export const syncOverview = () => invoke<SyncStatus>('sync_overview');
export const chooseSyncClient = () => invoke<SyncStatus>('sync_choose_client');
export const connectSync = (deviceName: string) => invoke<SyncStatus>('sync_connect', { deviceName });
export const disconnectSync = () => invoke<SyncStatus>('sync_disconnect');
export const syncNow = (options: { claim?: boolean; resolve?: string } = {}) =>
  invoke<SyncOutcome>('sync_now', { claim: options.claim ?? false, resolve: options.resolve ?? null });
