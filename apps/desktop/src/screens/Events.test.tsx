import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { request, type State } from '../api';
import { Events } from './Events';

vi.mock('../api', () => ({ request: vi.fn() }));

const state = { saves: [{ id: 's1', name: 'Sinnoh', filename: 'pt.sav', game: 'Platinum', generation: 4, trainer: 'TEST' }], bank: { boxCount: 1, entries: [] }, operations: [], needsAttention: false } as State;
const base = { destination: '', needsItem: true, state: 'NotEnabled', prerequisite: null, history: 'Distributed.' };
const events = [
  { ...base, id: 'pt-member', title: 'Member Card', unlocks: 'Darkrai.', distributed: true, refusal: null },
  { ...base, id: 'pt-azure', title: 'Azure Flute', unlocks: 'Arceus.', distributed: false, refusal: 'Unreleased content is listed for the record and cannot be activated.' },
];
const calls = () => vi.mocked(request).mock.calls.filter(([m]) => m === 'activate_event');
let fail = false;
const setState = vi.fn();

beforeEach(() => {
  fail = false;
  setState.mockReset();
  vi.mocked(request).mockReset();
  vi.mocked(request).mockImplementation((async (method: string) => {
    if (method === 'events') return { saveId: 's1', hash: 'abc', events, history: [] };
    if (fail) throw new Error('Response interrupted.');
    return state;
  }) as typeof request);
});
afterEach(cleanup);

async function open() {
  render(<Events state={state} setState={setState} />);
  fireEvent.click(await screen.findByRole('button', { name: 'Activate Member Card' }));
  return screen.getByRole('dialog', { hidden: true });
}

it('activates only after confirming, and never offers unreleased content', async () => {
  const dialog = await open();
  expect(screen.queryByRole('button', { name: 'Activate Azure Flute' })).toBeNull();
  expect(calls()).toHaveLength(0);
  fireEvent.click(within(dialog).getByRole('button', { name: 'Activate', hidden: true }));
  await waitFor(() => expect(setState).toHaveBeenCalledWith(state));
  expect(calls()[0]![1]).toEqual({ operationId: expect.any(String), saveId: 's1', eventId: 'pt-member', expectedHash: 'abc' });
});

it('does not claim success when the host fails, and retries the same request', async () => {
  const dialog = await open();
  fail = true;
  fireEvent.click(within(dialog).getByRole('button', { name: 'Activate', hidden: true }));
  expect(await screen.findByText(/not confirmed/)).toBeTruthy();
  expect(setState).not.toHaveBeenCalled();
  fireEvent.click(within(dialog).getByRole('button', { name: 'Retry', hidden: true }));
  await waitFor(() => expect(calls()).toHaveLength(2));
  expect(calls()[1]![1]).toEqual(calls()[0]![1]);
});
