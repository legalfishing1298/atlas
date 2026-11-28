import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { Sidebar } from './shell/Sidebar';
import { SyncAgent } from './SyncAgent';
import { SyncSettings } from './screens/SyncSettings';
import { chooseSyncClient, connectSync, syncNow, syncOverview, type SyncStatus } from './syncApi';
import { resetSync } from './syncStore';

vi.mock('./syncApi', () => ({
  syncAvailable: () => true, syncOverview: vi.fn(), chooseSyncClient: vi.fn(), connectSync: vi.fn(), disconnectSync: vi.fn(), syncNow: vi.fn(),
}));

const status: SyncStatus = {
  connected: true, signedIn: true, clientChosen: true, deviceName: 'Deck', readOnly: false, mainDevice: true,
  mainDeviceName: 'Deck', localChanges: false, lastSyncedAt: null,
};

beforeEach(() => {
  resetSync();
  localStorage.setItem('atlas.sync.auto', 'off');
  vi.mocked(syncOverview).mockResolvedValue(status);
  vi.mocked(syncNow).mockReset().mockResolvedValue({ result: 'upToDate', status });
});
afterEach(cleanup);

it('offers only the client file before one is chosen, and sign-in after', async () => {
  const fresh = { ...status, connected: false, signedIn: false, clientChosen: false, deviceName: 'This device' };
  vi.mocked(syncOverview).mockResolvedValue(fresh);
  vi.mocked(chooseSyncClient).mockResolvedValue({ ...fresh, clientChosen: true });
  vi.mocked(connectSync).mockResolvedValue(status);
  render(<SyncSettings />);
  fireEvent.click(await screen.findByRole('button', { name: 'Choose client file…' }));
  expect(screen.queryByRole('button', { name: 'Sync now' })).toBeNull();
  const signIn = await screen.findByRole('button', { name: 'Sign in with Google' });
  fireEvent.change(screen.getByLabelText('This device’s name'), { target: { value: '' } });
  expect(signIn).toHaveProperty('disabled', true);
  fireEvent.change(screen.getByLabelText('This device’s name'), { target: { value: 'Deck' } });
  fireEvent.click(signIn);
  await screen.findByRole('button', { name: 'Sync now' });
  expect(connectSync).toHaveBeenCalledWith('Deck');
});

it('is a single button when the client is built in', async () => {
  vi.mocked(syncOverview).mockResolvedValue({ ...status, connected: false, signedIn: false, builtInClient: true, deviceName: 'This device' });
  vi.mocked(connectSync).mockResolvedValue(status);
  render(<SyncSettings />);
  fireEvent.click(await screen.findByRole('button', { name: 'Sign in with Google' }));
  expect(connectSync).toHaveBeenCalledWith(expect.stringMatching(/^My /));
  expect(screen.queryByRole('button', { name: /Choose/ })).toBeNull();
});

it('shows in the sidebar only what sync reported', async () => {
  render(<><Sidebar current="home" go={vi.fn()} /><SyncSettings /></>);
  await screen.findByText('Drive sync on');
  resetSync();
  await screen.findByText('This device only');
});

it('resolves a conflict only after the user chooses and confirms', async () => {
  vi.mocked(syncNow).mockResolvedValueOnce({
    result: 'conflict', reason: 'This device and Drive both changed.', status,
    versions: [{ id: 'v2', writerName: 'Desktop', createdAt: '2026-11-28T10:00:00Z' }],
  });
  render(<SyncSettings />);
  fireEvent.click(await screen.findByRole('button', { name: 'Sync now' }));
  await screen.findByText('Choose which collection to keep');
  expect(syncNow).toHaveBeenCalledTimes(1);
  fireEvent.click(screen.getByRole('button', { name: 'Use this' }));
  expect(syncNow).toHaveBeenCalledTimes(1);
  fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Use Drive’s version' }));
  await waitFor(() => expect(syncNow).toHaveBeenLastCalledWith({ resolve: 'v2' }));
});

it('says a follower is read-only and reloads after Drive replaces the collection', async () => {
  localStorage.setItem('atlas.sync.auto', 'on');
  const follower = { ...status, readOnly: true, mainDevice: false, mainDeviceName: 'Desktop' };
  vi.mocked(syncOverview).mockResolvedValue(follower);
  vi.mocked(syncNow).mockResolvedValue({ result: 'downloaded', status: follower });
  const reload = vi.fn();
  render(<SyncAgent changed={1} reload={reload} open={vi.fn()} />);
  await screen.findByText(/Read-only here: “Desktop”/);
  await waitFor(() => expect(reload).toHaveBeenCalled());
});

it('reports a failed sync instead of success', async () => {
  vi.mocked(syncNow).mockRejectedValue('Google Drive could not be reached');
  render(<SyncSettings />);
  fireEvent.click(await screen.findByRole('button', { name: 'Sync now' }));
  expect(await screen.findByRole('alert')).toHaveProperty('textContent', 'Google Drive could not be reached');
});
