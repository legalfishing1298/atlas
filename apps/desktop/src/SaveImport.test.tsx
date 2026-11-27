import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { chooseIdleAnimation, ensureModelIdle, ImportReviewDialog, playIdleAnimation, SaveBrowser, setModelPlayback, type AnimatedModelViewer } from './SaveImport';
import { cancelSaveImport, confirmSaveImport, getModelPackStatus, getPokemonModel, getPokemonSprite, getSpritePackStatus, request, type ImportPreview } from './api';
vi.mock('./api', async importOriginal => ({ ...await importOriginal<typeof import('./api')>(), request: vi.fn(), confirmSaveImport: vi.fn(), cancelSaveImport: vi.fn(), getPokemonSprite: vi.fn(), getPokemonModel: vi.fn(), getModelPackStatus: vi.fn(), getSpritePackStatus: vi.fn() }));
const preview: ImportPreview = { token: 'review-1', filename: 'fixture.sav', duplicate: false, review: { game: 'emerald', gameName: 'Pokémon Emerald', platform: 'Game Boy Advance', format: 'SAV3E', versionCode: 'E', supportState: 'fixture-tested-read-only', evidence: 'Synthetic fixture coverage.', limitations: 'Native writes remain disabled.', generation: 3, context: 'Gen3', language: 'English', maxSpecies: 386, nativeCapacity: 420, pokedexSeen: 1, pokedexCaught: 1, trainer: 'TEST', trainerId: 123, secretId: 456, playTime: '12:34:00', boxed: 1, boxCount: 14, slotsPerBox: 30, hash: 'abc', byteLength: 131072, invalidRecords: 0, boxes: [{ index: 0, name: 'BOX 1', pokemon: [{ slot: 0, species: 133, speciesName: 'Eevee', nickname: 'EEVEE', level: 5, form: 0, shiny: false, gender: 0, isEgg: false, checksumValid: true }] }] } };
beforeEach(() => { vi.mocked(cancelSaveImport).mockResolvedValue(); vi.mocked(getPokemonSprite).mockResolvedValue(null); vi.mocked(getPokemonModel).mockResolvedValue(null); vi.mocked(getModelPackStatus).mockResolvedValue({ configured: false, name: null }); vi.mocked(getSpritePackStatus).mockResolvedValue({ configured: false, name: null }); });
afterEach(() => { cleanup(); vi.resetAllMocks(); });
it('prefers a looping idle animation and never loops an action as idle', () => {
  expect(chooseIdleAnimation(['attack01', 'defaultidle01', 'defaultwait01_loop'])).toBe('defaultwait01_loop');
  expect(chooseIdleAnimation(['model|001aidle', 'model|001run'])).toBe('model|001aidle');
  expect(chooseIdleAnimation(['roar01', 'attack01'])).toBeUndefined();
});
it('plays the selected idle clip forever', () => {
  const viewer = document.createElement('div') as AnimatedModelViewer;
  viewer.availableAnimations = ['attack01', 'defaultwait01_loop'];
  viewer.play = vi.fn();
  expect(playIdleAnimation(viewer)).toBe('defaultwait01_loop');
  expect(viewer.animationName).toBe('defaultwait01_loop');
  expect(viewer.play).toHaveBeenCalledWith({ repetitions: Infinity });
});
it('adds a procedural idle only when the model has no safe animation clip', () => {
  const staticViewer = document.createElement('div') as AnimatedModelViewer;
  staticViewer.availableAnimations = [];
  expect(ensureModelIdle(staticViewer)).toBeUndefined();
  expect(staticViewer).toHaveClass('procedural-idle');
  const animatedViewer = document.createElement('div') as AnimatedModelViewer;
  animatedViewer.availableAnimations = ['ArmatureAction'];
  animatedViewer.play = vi.fn();
  expect(ensureModelIdle(animatedViewer)).toBe('ArmatureAction');
  expect(animatedViewer).not.toHaveClass('procedural-idle');
});
it('pauses hidden and battery-saving model viewers', () => {
  const viewer = document.createElement('div') as AnimatedModelViewer;
  viewer.availableAnimations = ['defaultwait01_loop'];
  viewer.play = vi.fn();
  viewer.pause = vi.fn();
  expect(setModelPlayback(viewer, true, true)).toBe('defaultwait01_loop');
  expect(viewer.play).toHaveBeenCalledWith({ repetitions: Infinity });
  setModelPlayback(viewer, false, true);
  setModelPlayback(viewer, true, false);
  expect(viewer.pause).toHaveBeenCalledTimes(2);
});
it('review never commits until explicit confirmation and submits the chosen name', async () => {
  const imported = vi.fn(); vi.mocked(confirmSaveImport).mockResolvedValue({} as never);
  render(<ImportReviewDialog preview={preview} onCancel={vi.fn()} onImported={imported}/>);
  expect(confirmSaveImport).not.toHaveBeenCalled();
  fireEvent.change(screen.getByLabelText('Playthrough name'), { target: { value: ' My Hoenn journey ' } });
  fireEvent.click(screen.getByRole('button', { name: 'Import managed copy' }));
  await waitFor(() => expect(imported).toHaveBeenCalledOnce());
  expect(confirmSaveImport).toHaveBeenCalledWith('review-1', 'My Hoenn journey');
});
it('cancel discards the native pending import without committing', async () => {
  const cancelled = vi.fn(); render(<ImportReviewDialog preview={preview} onCancel={cancelled} onImported={vi.fn()}/>);
  fireEvent.click(screen.getByRole('button', { name: /^Cancel$/ }));
  await waitFor(() => expect(cancelled).toHaveBeenCalledOnce());
  expect(cancelSaveImport).toHaveBeenCalledWith('review-1'); expect(confirmSaveImport).not.toHaveBeenCalled();
});
it('duplicates and blank names cannot be imported', () => {
  render(<ImportReviewDialog preview={{ ...preview, duplicate: true }} onCancel={vi.fn()} onImported={vi.fn()}/>);
  expect(screen.getByRole('button', { name: 'Import managed copy' })).toBeDisabled();
  expect(screen.getByRole('alert')).toHaveTextContent('already in your library');
});
it('stale-source failure stays in the review dialog without claiming success', async () => {
  const imported = vi.fn(); vi.mocked(confirmSaveImport).mockRejectedValue(new Error('The save changed after review.'));
  render(<ImportReviewDialog preview={preview} onCancel={vi.fn()} onImported={imported}/>);
  fireEvent.click(screen.getByRole('button', { name: 'Import managed copy' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('changed after review');
  expect(imported).not.toHaveBeenCalled();
});
it('browses actual backend box data without party or transfer controls', async () => {
  vi.mocked(request).mockResolvedValue({ review: preview.review, backups: [] });
  render(<SaveBrowser save={{ id: 'save-1', name: 'Hoenn', game: 'emerald', trainer: 'TEST', hash: 'abc', boxed: 1, importedAt: '2026-11-25T12:00:00Z' }} onBack={vi.fn()}/>);
  fireEvent.click(await screen.findByRole('button', { name: 'Eevee, slot 1' }));
  expect(screen.getByText('EEVEE')).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Store in Atlas' })).toBeInTheDocument();
  expect(screen.getByText(/managed working copy/)).toBeInTheDocument();
  expect(request).toHaveBeenCalledWith('save_detail', { id: 'save-1' });
  expect(screen.queryByRole('button', { name: /Transfer/ })).not.toBeInTheDocument();
});
it('reviews without writing, then applies the exact reviewed deposit', async () => {
  const changed = vi.fn();
  const collection = { storedCount: 1 } as never;
  const emptyReview = { ...preview.review, boxed: 0, boxes: [{ ...preview.review.boxes[0], pokemon: [] }] };
  vi.mocked(request)
    .mockResolvedValueOnce({ review: preview.review, backups: [] })
    .mockResolvedValueOnce({ operationId: 'operation-1', saveId: 'save-1', sourceBox: 0, sourceSlot: 0, expectedHash: 'abc', boxId: 'box-1', slot: 3, boxName: 'Box 1', pokemon: preview.review.boxes[0].pokemon[0], resultHash: 'def', warning: 'Managed copy only.' })
    .mockResolvedValueOnce(collection)
    .mockResolvedValueOnce({ review: emptyReview, backups: [] });
  render(<SaveBrowser save={{ id: 'save-1', name: 'Hoenn', game: 'emerald', trainer: 'TEST', hash: 'abc', boxed: 1, importedAt: '2026-11-25T12:00:00Z' }} onBack={vi.fn()} onCollectionChanged={changed}/>);
  fireEvent.click(await screen.findByRole('button', { name: 'Eevee, slot 1' }));
  fireEvent.click(screen.getByRole('button', { name: 'Store in Atlas' }));
  await screen.findByRole('dialog');
  expect(changed).not.toHaveBeenCalled();
  expect(request).toHaveBeenCalledWith('preview_deposit', { saveId: 'save-1', sourceBox: 0, sourceSlot: 0, expectedHash: 'abc' });
  expect(vi.mocked(request).mock.calls.some(([method]) => method === 'deposit_pokemon')).toBe(false);
  fireEvent.click(screen.getByRole('button', { name: 'Apply deposit' }));
  await waitFor(() => expect(changed).toHaveBeenCalledWith(collection));
  expect(request).toHaveBeenCalledWith('deposit_pokemon', { operationId: 'operation-1', saveId: 'save-1', sourceBox: 0, sourceSlot: 0, expectedHash: 'abc', boxId: 'box-1', slot: 3 });
});
it('cancels a deposit review without writing', async () => {
  vi.mocked(request).mockResolvedValueOnce({ review: preview.review, backups: [] })
    .mockResolvedValueOnce({ operationId: 'operation-1', saveId: 'save-1', sourceBox: 0, sourceSlot: 0, expectedHash: 'abc', boxId: 'box-1', slot: 0, boxName: 'Box 1', pokemon: preview.review.boxes[0].pokemon[0] });
  render(<SaveBrowser save={{ id: 'save-1', name: 'Hoenn', game: 'emerald', trainer: 'TEST', hash: 'abc', boxed: 1, importedAt: '' }} onBack={vi.fn()}/>);
  fireEvent.click(await screen.findByRole('button', { name: 'Eevee, slot 1' }));
  fireEvent.click(screen.getByRole('button', { name: 'Store in Atlas' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Cancel' }));
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  expect(vi.mocked(request).mock.calls.some(([method]) => method === 'deposit_pokemon')).toBe(false);
});
it('keeps the exact operation for retry after an uncertain response', async () => {
  const plan = { operationId: 'operation-1', saveId: 'save-1', sourceBox: 0, sourceSlot: 0, expectedHash: 'abc', boxId: 'box-1', slot: 0, boxName: 'Box 1', pokemon: preview.review.boxes[0].pokemon[0] };
  const changed = vi.fn();
  vi.mocked(request).mockResolvedValueOnce({ review: preview.review, backups: [] }).mockResolvedValueOnce(plan)
    .mockRejectedValueOnce(new Error('Response interrupted')).mockRejectedValueOnce(new Error('Still unavailable'));
  render(<SaveBrowser save={{ id: 'save-1', name: 'Hoenn', game: 'emerald', trainer: 'TEST', hash: 'abc', boxed: 1, importedAt: '' }} onBack={vi.fn()} onCollectionChanged={changed}/>);
  fireEvent.click(await screen.findByRole('button', { name: 'Eevee, slot 1' }));
  fireEvent.click(screen.getByRole('button', { name: 'Store in Atlas' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Apply deposit' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('Response interrupted');
  fireEvent.click(screen.getByRole('button', { name: 'Retry same deposit' }));
  await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('Still unavailable'));
  const commits = vi.mocked(request).mock.calls.filter(([method]) => method === 'deposit_pokemon');
  expect(commits).toHaveLength(2);
  expect(commits[0]).toEqual(commits[1]);
  expect(changed).not.toHaveBeenCalled();
});
it('renders an exact locally resolved sprite without changing accessible identity', async () => {
  vi.mocked(getPokemonSprite).mockResolvedValue({ source: 'data:image/png;base64,iVBORw0KGgo=', exact: true });
  vi.mocked(request).mockResolvedValue({ review: preview.review, backups: [] });
  render(<SaveBrowser save={{ id: 'save-1', name: 'Hoenn', game: 'emerald', trainer: 'TEST', hash: 'abc', boxed: 1, importedAt: '2026-11-25T12:00:00Z' }} onBack={vi.fn()}/>);
  const slot = await screen.findByRole('button', { name: 'Eevee, slot 1' });
  await waitFor(() => expect(slot.querySelector('img.pokemon-sprite')).toBeInTheDocument());
  expect(getPokemonSprite).toHaveBeenCalledWith(expect.objectContaining({ species: 133, form: 0, shiny: false }));
});
it('explains missing visual packs in the selected Pokémon viewer', async () => {
  const openAssets = vi.fn(); vi.mocked(request).mockResolvedValue({ review: preview.review, backups: [] });
  render(<SaveBrowser save={{ id: 'save-1', name: 'Hoenn', game: 'emerald', trainer: 'TEST', hash: 'abc', boxed: 1, importedAt: '2026-11-25T12:00:00Z' }} onBack={vi.fn()} onOpenAssets={openAssets}/>);
  fireEvent.click(await screen.findByRole('button', { name: 'Eevee, slot 1' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Open asset settings' }));
  expect(openAssets).toHaveBeenCalledOnce();
  expect(screen.getByText('No visual asset packs are connected.')).toBeInTheDocument();
});
it('compares a selected backup to the inspected managed save', async () => {
  const backup = { id: 'backup-1', reason: 'Initial import', hash: 'old', createdAt: '2026-11-25T12:00:00Z' };
  vi.mocked(request).mockResolvedValueOnce({ review: preview.review, backups: [backup] })
    .mockResolvedValueOnce({ before: { boxed: 1 }, after: { boxed: 0 }, slots: [
      { box: 0, slot: 0, before: preview.review.boxes[0].pokemon[0], after: null },
    ] });
  render(<SaveBrowser save={{ id: 'save-1', name: 'Hoenn', game: 'emerald', trainer: 'TEST', hash: 'abc', boxed: 0, importedAt: backup.createdAt }} onBack={vi.fn()}/>);
  fireEvent.click(await screen.findByText('Compatibility, backup & source details'));
  fireEvent.click(screen.getByRole('button', { name: 'Compare with managed save' }));
  expect(await screen.findByText(/Box 1, slot 1: Eevee.*Empty/)).toBeInTheDocument();
  expect(request).toHaveBeenCalledWith('compare_save_backup', { saveId: 'save-1', backupId: 'backup-1', expectedHash: 'abc' });
});
