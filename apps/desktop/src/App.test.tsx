import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { request } from './api';
import { App } from './App';

vi.mock('./api', () => ({ request: vi.fn(), prepareImport: vi.fn(), confirmImport: vi.fn(), cancelImport: vi.fn() }));

const state = { saves: [{ id: 's1', name: 'Hoenn', game: 'Emerald' }], bank: { boxCount: 1, entries: [] }, needsAttention: false };
const contents = { saveId: 's1', hash: 'abc', readOnlyReason: null, boxes: [{ index: 0, name: 'Box 1', slotCount: 30, pokemon: [{ slot: 0, speciesName: 'Eevee', nickname: 'EEVEE', level: 20, shiny: false }] }] };
const plan = { operationId: 'op', saveId: 's1', box: 0, slot: 0, expectedHash: 'abc', speciesName: 'Eevee', nickname: '', level: 20 };
const exact = { operationId: 'op', saveId: 's1', box: 0, slot: 0, expectedHash: 'abc' };
const commits = () => vi.mocked(request).mock.calls.filter(([m]) => m === 'deposit');
let fail = false;

beforeEach(() => {
  fail = false;
  vi.mocked(request).mockReset();
  vi.mocked(request).mockImplementation((async (method: string) => {
    if (method === 'state') return state;
    if (method === 'read_save') return contents;
    if (method === 'backups') return [];
    if (method === 'preview_deposit') return plan;
    if (fail) throw new Error('Response interrupted');
    return state;
  }) as typeof request);
});
afterEach(cleanup);

async function review() {
  render(<App />);
  fireEvent.click(await screen.findByRole('button', { name: 'Eevee, save slot 1' }));
  fireEvent.click(screen.getByRole('button', { name: 'Move to Bank…' }));
  await screen.findByRole('dialog');
}

it('previews without writing, then applies the exact reviewed request', async () => {
  await review();
  expect(commits()).toHaveLength(0);
  fireEvent.click(screen.getByRole('button', { name: 'Confirm' }));
  expect(await screen.findByText('Moved to the Bank.')).toBeInTheDocument();
  expect(commits()).toEqual([['deposit', exact]]);
});

it('never reports success on failure and retries the same operation', async () => {
  fail = true;
  await review();
  fireEvent.click(screen.getByRole('button', { name: 'Confirm' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Retry' }));
  await waitFor(() => expect(commits()).toHaveLength(2));
  expect(commits()[0]).toEqual(commits()[1]);
  expect(screen.queryByText('Moved to the Bank.')).not.toBeInTheDocument();
});
