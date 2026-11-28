import { afterEach, expect, it, vi } from 'vitest';
import { invoke as tauriInvoke } from '@tauri-apps/api/core';
import { isNative, request, prepareImport } from './api';

vi.mock('@tauri-apps/api/core', () => ({ invoke: vi.fn(), isTauri: vi.fn(() => !!(globalThis as { isTauri?: boolean }).isTauri) }));
type Global = { webkit?: unknown; isTauri?: boolean };
afterEach(() => { delete (globalThis as Global).webkit; delete (globalThis as Global).isTauri; vi.mocked(tauriInvoke).mockReset(); });
const bridge = (reply: object) => {
  const postMessage = vi.fn((_body: string) => Promise.resolve(JSON.stringify(reply)));
  (globalThis as Global).webkit = { messageHandlers: { atlas: { postMessage } } };
  return postMessage;
};

it('desktop keeps using Tauri even when a WebKit handler exists', async () => {
  (globalThis as Global).isTauri = true;
  const postMessage = bridge({ ok: true, result: 'native' });
  vi.mocked(tauriInvoke).mockResolvedValue({ saves: [] });
  await expect(request('state')).resolves.toEqual({ saves: [] });
  expect(tauriInvoke).toHaveBeenCalledWith('atlas_request', { method: 'state', payload: {} });
  expect(postMessage).not.toHaveBeenCalled();
  expect(isNative()).toBe(false);
});

it('the iPhone app sends the same command and arguments through the native bridge', async () => {
  const postMessage = bridge({ ok: true, result: { saves: [] } });
  expect(isNative()).toBe(true);
  await expect(request('read_save', { saveId: 's1' })).resolves.toEqual({ saves: [] });
  expect(JSON.parse(postMessage.mock.calls[0]![0])).toEqual({ command: 'atlas_request', args: { method: 'read_save', payload: { saveId: 's1' } } });
});

it('a native refusal is an error, never a result', async () => {
  bridge({ ok: false, error: 'This import review expired.' });
  await expect(prepareImport()).rejects.toThrow('This import review expired.');
});

it('a plain browser reaches nothing', async () => {
  await expect(request('state')).rejects.toThrow('npm run dev');
});
