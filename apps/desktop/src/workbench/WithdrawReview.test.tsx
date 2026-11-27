import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { request } from '../api';
import { WithdrawReview } from './WithdrawReview';

vi.mock('../api', () => ({ request: vi.fn() }));

const pokemon = { id: 'mon-1', nickname: 'KEEPER', speciesName: 'Eevee', nativeFormat: 'SAV3E' } as never;
const saves = [{ id: 'save-1', name: 'Hoenn' }] as never;
const detail = { review: { format: 'SAV3E', hash: 'abc', slotsPerBox: 30, boxes: [{ index: 0, name: 'BOX 1', pokemon: [{ slot: 0 }] }] } };
const plan = { operationId: 'op-1', pokemonId: 'mon-1', saveId: 'save-1', saveName: 'Hoenn', targetBox: 0, targetSlot: 1, expectedHash: 'abc', resultHash: 'def', warning: 'Managed copy only.', pokemon: { speciesName: 'Eevee' } };
const exact = { operationId: 'op-1', pokemonId: 'mon-1', saveId: 'save-1', targetBox: 0, targetSlot: 1, expectedHash: 'abc' };
const commits = () => vi.mocked(request).mock.calls.filter(([method]) => method === 'withdraw_pokemon');

afterEach(cleanup);
beforeEach(() => {
  vi.mocked(request).mockReset();
  HTMLDialogElement.prototype.showModal = function () { this.setAttribute('open', ''); };
  HTMLDialogElement.prototype.close = function () { this.removeAttribute('open'); };
});

async function review() {
  fireEvent.change(screen.getByLabelText('Managed save'), { target: { value: 'save-1' } });
  await screen.findByLabelText('Empty slot');
  fireEvent.click(screen.getByRole('button', { name: 'Review withdrawal' }));
  await screen.findByRole('button', { name: 'Apply withdrawal' });
}

it('previews the first empty slot without writing, then applies the exact plan', async () => {
  const done = vi.fn();
  vi.mocked(request).mockResolvedValueOnce(detail).mockResolvedValueOnce(plan).mockResolvedValueOnce({ storedCount: 0 });
  render(<WithdrawReview pokemon={pokemon} saves={saves} onDone={done} onClose={vi.fn()} />);
  await review();
  expect(request).toHaveBeenCalledWith('preview_withdraw', { pokemonId: 'mon-1', saveId: 'save-1', targetBox: 0, targetSlot: 1, expectedHash: 'abc' });
  expect(commits()).toHaveLength(0);
  fireEvent.click(screen.getByRole('button', { name: 'Apply withdrawal' }));
  await waitFor(() => expect(done).toHaveBeenCalledWith({ storedCount: 0 }));
  expect(commits()).toEqual([['withdraw_pokemon', exact]]);
});

it('retries the same operation and never reports success after failures', async () => {
  const done = vi.fn();
  vi.mocked(request).mockResolvedValueOnce(detail).mockResolvedValueOnce(plan)
    .mockRejectedValueOnce(new Error('Response interrupted')).mockRejectedValueOnce(new Error('Still unavailable'));
  render(<WithdrawReview pokemon={pokemon} saves={saves} onDone={done} onClose={vi.fn()} />);
  await review();
  fireEvent.click(screen.getByRole('button', { name: 'Apply withdrawal' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Retry same withdrawal' }));
  await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('Still unavailable'));
  expect(commits()).toEqual([['withdraw_pokemon', exact], ['withdraw_pokemon', exact]]);
  expect(done).not.toHaveBeenCalled();
});

it('blocks a save of another format', async () => {
  vi.mocked(request).mockResolvedValueOnce({ review: { ...detail.review, format: 'SAV3RS' } });
  render(<WithdrawReview pokemon={pokemon} saves={saves} onDone={vi.fn()} onClose={vi.fn()} />);
  fireEvent.change(screen.getByLabelText('Managed save'), { target: { value: 'save-1' } });
  await screen.findByText(/cannot receive this Pokémon/);
  expect(screen.getByRole('button', { name: 'Review withdrawal' })).toBeDisabled();
});

it('falls back when native names are blank', async () => {
  const blank = { ...(pokemon as object), nickname: '          ' } as never;
  vi.mocked(request).mockResolvedValueOnce({ review: { ...detail.review, boxes: [{ index: 0, name: '', pokemon: [] }] } });
  render(<WithdrawReview pokemon={blank} saves={saves} onDone={vi.fn()} onClose={vi.fn()} />);
  expect(screen.getByRole('heading', { name: 'Return Eevee to a save' })).toBeInTheDocument();
  fireEvent.change(screen.getByLabelText('Managed save'), { target: { value: 'save-1' } });
  expect(await screen.findByRole('option', { name: 'Box 1' })).toBeInTheDocument();
});
