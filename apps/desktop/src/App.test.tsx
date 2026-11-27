import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { confirmUpdate, exportSave, loadSprite, prepareUpdate, request } from './api';
import { App } from './App';

vi.mock('./api', () => ({
  request: vi.fn(), prepareImport: vi.fn(), confirmImport: vi.fn(), cancelImport: vi.fn(),
  spritePackStatus: vi.fn(), chooseSpritePack: vi.fn(), loadSprite: vi.fn(), exportSave: vi.fn(), prepareUpdate: vi.fn(), confirmUpdate: vi.fn(),
}));

const mon = { slot: 0, species: 133, form: 0, gender: 0, speciesName: 'Eevee', nickname: 'EEVEE', level: 20, shiny: false };
const stored = { ...mon, id: 'b1', box: 0, generation: 3, sourceName: 'Hoenn' };
const saves = [{ id: 's1', name: 'Hoenn', filename: 'emerald.sav', game: 'Emerald', generation: 3, trainer: 'TEST' }];
let state: object;
const contents = { saveId: 's1', hash: 'abc', readOnlyReason: null, boxes: [{ index: 0, name: 'Box 1', slotCount: 30, pokemon: [mon] }] };
const plan = { operationId: 'op', saveId: 's1', box: 0, slot: 0, expectedHash: 'abc', speciesName: 'Eevee', nickname: '', level: 20 };
const exact = { operationId: 'op', saveId: 's1', box: 0, slot: 0, expectedHash: 'abc' };
const calls = (method: string) => vi.mocked(request).mock.calls.filter(([m]) => m === method);
let fail = false;

beforeEach(() => {
  fail = false;
  state = { saves, bank: { boxCount: 1, entries: [] }, operations: [], needsAttention: false };
  vi.mocked(loadSprite).mockResolvedValue(null);
  vi.mocked(request).mockReset();
  vi.mocked(request).mockImplementation((async (method: string) => {
    if (method === 'state') return state;
    if (method === 'read_save') return contents;
    if (method === 'backups') return [];
    if (method === 'bank_detail') return { ...mon, ivs: [31, 1, 2, 3, 4, 5], evs: [0, 0, 0, 0, 0, 0], moves: ['Tackle'], nature: 'Hardy', ability: 'Run Away', item: '', originalTrainer: 'TEST', journey: [{ at: '2026-11-27T00:00:00Z', kind: 'deposit', saveName: 'Hoenn' }] };
    if (method === 'preview_deposit' || method === 'preview_withdraw') return plan;
    if (fail) throw new Error('Response interrupted');
    return state;
  }) as typeof request);
});
afterEach(cleanup);

async function openTransfer() {
  render(<App />);
  await screen.findByRole('button', { name: 'Open Games' });
  fireEvent.click(screen.getByRole('button', { name: 'Transfer' }));
  return screen.findByRole('button', { name: 'Eevee, save slot 1' });
}
async function review() {
  fireEvent.click(await openTransfer());
  fireEvent.click(screen.getByRole('button', { name: 'Move to Bank…' }));
  await screen.findByRole('dialog');
}

it('offers a clean first run without invented games', async () => {
  state = { saves: [], bank: { boxCount: 1, entries: [] }, operations: [], needsAttention: false };
  render(<App />);
  await waitFor(() => expect(screen.getByRole('button', { name: 'Add a Save' })).toBeEnabled());
  expect(screen.getByText('0 Pokémon stored')).toBeInTheDocument();
  expect(screen.queryByText('Emerald')).not.toBeInTheDocument();
});

it('previews without writing, then applies the exact reviewed request', async () => {
  await review();
  expect(calls('deposit')).toHaveLength(0);
  fireEvent.click(screen.getByRole('button', { name: 'Confirm' }));
  expect(await screen.findByText('Moved to the Bank.')).toBeInTheDocument();
  expect(calls('deposit')).toEqual([['deposit', exact]]);
});

it('never reports success on failure and retries the same operation', async () => {
  fail = true;
  await review();
  fireEvent.click(screen.getByRole('button', { name: 'Confirm' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Retry' }));
  await waitFor(() => expect(calls('deposit')).toHaveLength(2));
  expect(calls('deposit')[0]).toEqual(calls('deposit')[1]);
  expect(screen.queryByText('Moved to the Bank.')).not.toBeInTheDocument();
});

it('only stages a review when a Pokémon is dropped', async () => {
  const slot = await openTransfer();
  const bank = screen.getByRole('region', { name: 'Bank' });
  const data: Record<string, string> = {};
  const dataTransfer = { setData: (k: string, v: string) => { data[k] = v; }, getData: (k: string) => data[k] ?? '', get types() { return Object.keys(data); } };
  fireEvent.dragStart(slot, { dataTransfer });
  fireEvent.drop(bank, { dataTransfer });
  await screen.findByRole('dialog');
  expect(calls('preview_deposit')).toHaveLength(1);
  expect(calls('deposit')).toHaveLength(0);
});

it('shows real stored facts and carries the selection into a transfer', async () => {
  state = { saves, bank: { boxCount: 1, entries: [stored] }, operations: [], needsAttention: false };
  render(<App />);
  await screen.findByRole('button', { name: 'Open Games' });
  fireEvent.click(screen.getByRole('button', { name: 'My Collection' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Eevee, Bank slot 1' }));
  expect(await screen.findByText('Tackle')).toBeInTheDocument();
  expect(screen.getByRole('heading', { name: 'Journey' })).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Move to a save…' }));
  expect(await screen.findByText('Choose an empty slot for Eevee.')).toBeInTheDocument();
});

it('exports under a new name and reports only a confirmed file', async () => {
  vi.mocked(exportSave).mockResolvedValueOnce(null).mockRejectedValueOnce(new Error('That file already exists.')).mockResolvedValueOnce({ filename: 'out.sav' });
  await openTransfer();
  const button = screen.getByRole('button', { name: 'Export save…' });
  fireEvent.click(button);
  await waitFor(() => expect(button).toBeEnabled());
  expect(screen.queryByText(/Exported/)).not.toBeInTheDocument();
  fireEvent.click(button);
  expect(await screen.findByRole('alert')).toHaveTextContent('already exists');
  await waitFor(() => expect(button).toBeEnabled());
  fireEvent.click(button);
  expect(await screen.findByText(/Exported “out.sav”/)).toBeInTheDocument();
  expect(exportSave).toHaveBeenCalledWith('s1', 'Hoenn (Atlas).sav');
});

it('replaces a save only after the review is confirmed', async () => {
  vi.mocked(prepareUpdate).mockResolvedValue({ token: 't1', filename: 'played.sav', missing: ['Eevee'], boxedBefore: 2, boxedAfter: 1 });
  vi.mocked(confirmUpdate).mockRejectedValueOnce(new Error('Response interrupted')).mockResolvedValueOnce(state as never);
  await openTransfer();
  fireEvent.click(screen.getByRole('button', { name: 'Update from file…' }));
  expect(await screen.findByText(/Not found in this file/)).toBeInTheDocument();
  expect(confirmUpdate).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole('button', { name: 'Replace' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('Response interrupted');
  expect(screen.queryByText('Save updated.')).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Replace' }));
  expect(await screen.findByText('Save updated.')).toBeInTheDocument();
  expect(confirmUpdate).toHaveBeenNthCalledWith(2, 't1');
});
