import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { addGame, addScannedGames, downloadEmulator, emulatorDownloadPlan, finishSetup, reviewScannedSave, scanFolder, setupStatus, chooseRom, confirmImport, confirmUpdate, emulatorStatus, exportSave, gameFiles, gameLibrary, loadSprite, playGame, newGameSaves, playNew, reviewNewGameSave, pokemonProfile, prepareUpdate, request } from './api';
import { App } from './App';

vi.mock('./api', () => ({
  request: vi.fn(), prepareImport: vi.fn(), confirmImport: vi.fn(), cancelImport: vi.fn(),
  spritePackStatus: vi.fn(), chooseSpritePack: vi.fn(), loadSprite: vi.fn(), exportSave: vi.fn(), prepareUpdate: vi.fn(), confirmUpdate: vi.fn(),
  emulatorStatus: vi.fn(), gameFiles: vi.fn(), chooseRom: vi.fn(), playGame: vi.fn(), finishSession: vi.fn(), discardSession: vi.fn(),
  setFullscreen: vi.fn(), isFullscreen: vi.fn(), loadGameIcon: vi.fn(), pokespriteIcon: vi.fn(() => Promise.resolve(null)),
  addGame: vi.fn(), gameLibrary: vi.fn(), pokemonNotes: vi.fn(() => new Promise(() => {})), setPokemonNotes: vi.fn(), pokemonProfile: vi.fn(), playNew: vi.fn(), locateEmulator: vi.fn(),
  newGameSaves: vi.fn(), reviewNewGameSave: vi.fn(),
  setupStatus: vi.fn(), finishSetup: vi.fn(), openDownloadPage: vi.fn(), scanFolder: vi.fn(), addScannedGames: vi.fn(), reviewScannedSave: vi.fn(), emulatorDownloadPlan: vi.fn(), downloadEmulator: vi.fn(),
  isNative: vi.fn(() => false), onGamesAdded: vi.fn(() => Promise.resolve(() => {})), onDropHover: vi.fn(() => Promise.resolve(() => {})),
}));

const mon = { slot: 0, species: 133, form: 0, gender: 0, speciesName: 'Eevee', nickname: 'EEVEE', level: 20, shiny: false };
const stored = { ...mon, id: 'b1', box: 0, generation: 3, sourceName: 'Hoenn' };
const saves = [{ id: 's1', name: 'Hoenn', filename: 'emerald.sav', game: 'Emerald', generation: 3, trainer: 'TEST' }];
let state: object;
const contents = { saveId: 's1', hash: 'abc', readOnlyReason: null, boxes: [{ index: 0, name: 'Box 1', slotCount: 30, pokemon: [mon] }] };
const move = { kind: 'deposit', box: 0, slot: 0, bankBox: 0, bankSlot: 0 };
const item = { move, speciesName: 'Eevee', nickname: '', refusal: null, returning: false, changes: [], warnings: [], backwards: false, legality: null };
let items: object[] = [item];
const calls = (method: string) => vi.mocked(request).mock.calls.filter(([m]) => m === method);
let fail = false;

beforeEach(() => {
  fail = false;
  items = [item];
  state = { saves, bank: { boxCount: 1, entries: [] }, operations: [], needsAttention: false };
  vi.mocked(loadSprite).mockResolvedValue(null);
  vi.mocked(emulatorStatus).mockResolvedValue({ available: true, name: 'mGBA' });
  vi.mocked(gameFiles).mockResolvedValue({});
  vi.mocked(gameLibrary).mockResolvedValue([]);
  vi.mocked(setupStatus).mockResolvedValue({ completed: true, platform: 'macos', steamDeck: false, emulators: [] });
  vi.mocked(playGame).mockReset();
  vi.mocked(chooseRom).mockReset();
  vi.mocked(request).mockReset();
  vi.mocked(request).mockImplementation((async (method: string) => {
    if (method === 'state') return state;
    if (method === 'read_save') return contents;
    if (method === 'backups') return [];
    if (method === 'events') return { saveId: 's1', hash: 'abc', events: [], history: [] };
    if (method === 'bank_detail') return { ...mon, ivs: [31, 1, 2, 3, 4, 5], evs: [0, 0, 0, 0, 0, 0], moves: ['Tackle'], nature: 'Hardy', ability: 'Run Away', item: '', originalTrainer: 'TEST', journey: [{ at: '2026-11-27T00:00:00Z', kind: 'deposit', saveName: 'Hoenn' }] };
    if (method === 'preview_batch') return { operationId: 'op', saveId: 's1', expectedHash: 'abc', items };
    if (fail) throw new Error('Response interrupted');
    return state;
  }) as typeof request);
});
afterEach(cleanup);

async function openTransfer() {
  render(<App />);
  await screen.findByRole('button', { name: 'View Game' });
  fireEvent.click(screen.getByRole('button', { name: 'Transfer' }));
  return screen.findByRole('button', { name: 'Eevee, save slot 1' });
}
async function stage() {
  fireEvent.click(await openTransfer());
  fireEvent.click(screen.getByRole('button', { name: 'Empty Bank slot 1' }));
}
async function review() {
  await stage();
  fireEvent.click(screen.getByRole('button', { name: 'Apply 1 move…' }));
  await screen.findByRole('dialog');
}
const exact = { operationId: 'op', saveId: 's1', expectedHash: 'abc', moves: [move] };

it('offers a clean first run without invented games', async () => {
  state = { saves: [], bank: { boxCount: 1, entries: [] }, operations: [], needsAttention: false };
  render(<App />);
  await waitFor(() => expect(screen.getByRole('button', { name: 'Add a Game' })).toBeEnabled());
  expect(screen.getByRole('button', { name: 'Import a Save' })).toBeEnabled();
  expect(screen.queryByText('Emerald')).not.toBeInTheDocument();
});

it('stages without calling the backend and can undo', async () => {
  fireEvent.click(await openTransfer());
  // Selecting asks the host for a dry run (the inspector); staging itself adds no call.
  await screen.findByText('Can move to the Atlas Bank.');
  const checks = calls('preview_batch').length;
  fireEvent.click(screen.getByRole('button', { name: 'Empty Bank slot 1' }));
  expect(calls('preview_batch')).toHaveLength(checks);
  fireEvent.click(screen.getByRole('button', { name: 'Eevee staged into Bank slot 1' }));
  expect(screen.queryByRole('button', { name: /^Apply / })).not.toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Eevee, save slot 1' })).toBeInTheDocument();
});

it('previews without writing, then applies the exact reviewed request', async () => {
  await review();
  expect(calls('apply_batch')).toHaveLength(0);
  fireEvent.click(screen.getByRole('button', { name: 'Move 1 Pokémon' }));
  expect(await screen.findByText('Moved 1 Pokémon.')).toBeInTheDocument();
  expect(calls('apply_batch')).toEqual([['apply_batch', exact]]);
});

it('never reports success on failure and retries the same operation', async () => {
  fail = true;
  await review();
  fireEvent.click(screen.getByRole('button', { name: 'Move 1 Pokémon' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Retry' }));
  await waitFor(() => expect(calls('apply_batch')).toHaveLength(2));
  expect(calls('apply_batch')[0]).toEqual(calls('apply_batch')[1]);
  expect(screen.queryByText('Moved 1 Pokémon.')).not.toBeInTheDocument();
});

it('leaves refused moves out of what it applies', async () => {
  items = [item, { ...item, move: { ...move, slot: 5, bankSlot: 5 }, speciesName: 'Pikachu', refusal: 'Atlas already holds this Pokémon.' }];
  await review();
  expect(screen.getByText('Atlas already holds this Pokémon.')).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Move 1 Pokémon' }));
  await waitFor(() => expect(calls('apply_batch')).toEqual([['apply_batch', exact]]));
});

it('only stages when a Pokémon is dragged to the Bank', async () => {
  const slot = await openTransfer();
  const target = screen.getByRole('button', { name: 'Empty Bank slot 1' });
  fireEvent.pointerDown(slot, { button: 0, clientX: 10, clientY: 10 });
  fireEvent.pointerMove(window, { clientX: 200, clientY: 10 });
  fireEvent.pointerUp(target, { clientX: 200, clientY: 10 });
  expect(await screen.findByRole('button', { name: 'Apply 1 move…' })).toBeInTheDocument();
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  expect(calls('preview_batch')).toHaveLength(0);
});

it('shows real stored facts and carries the selection into a transfer', async () => {
  state = { saves, bank: { boxCount: 1, entries: [stored] }, operations: [], needsAttention: false };
  render(<App />);
  await screen.findByRole('button', { name: 'View Game' });
  fireEvent.click(screen.getByRole('button', { name: 'Pokémon' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Eevee, Bank slot 1' }));
  expect(await screen.findByText('Run Away')).toBeInTheDocument();
  expect(screen.getByText('Hardy')).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Move to a save…' }));
  expect(await screen.findByText('Choose a save slot for Eevee.')).toBeInTheDocument();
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
  // The button reads "Working…" until the failed attempt settles.
  fireEvent.click(await screen.findByRole('button', { name: 'Replace' }));
  expect(await screen.findByText('Save updated.')).toBeInTheDocument();
  expect(confirmUpdate).toHaveBeenNthCalledWith(2, 't1');
});

it('restores a backup only after the host review is confirmed', async () => {
  const backup = { backupId: 'k1', createdUtc: '2026-11-28T10:00:00Z', changeDescription: 'Before event' };
  const base = vi.mocked(request).getMockImplementation()!;
  vi.mocked(request).mockImplementation((async (method: string, payload?: object) => {
    if (method === 'backups') return [backup];
    if (method === 'preview_restore') return { ...backup, saveId: 's1', expectedHash: 'abc', boxedBefore: 1, boxedAfter: 2 };
    return base(method, payload);
  }) as typeof request);
  render(<App />);
  fireEvent.click(await screen.findByRole('button', { name: 'View Game' }));
  fireEvent.click(screen.getByRole('tab', { name: 'Saves' }));
  fireEvent.click(await screen.findByRole('button', { name: /^Restore backup from/ }));
  expect(await screen.findByText(/Boxed Pokémon: 1 now, 2 in the backup/)).toBeInTheDocument();
  expect(calls('restore_backup')).toHaveLength(0);
  fireEvent.click(screen.getByRole('button', { name: 'Restore' }));
  expect(await screen.findByText('Backup restored.')).toBeInTheDocument();
  expect(calls('restore_backup')).toEqual([['restore_backup', { saveId: 's1', backupId: 'k1', expectedHash: 'abc' }]]);
});

it('asks for a game file before offering Play', async () => {
  render(<App />);
  expect(await screen.findByRole('button', { name: 'Emerald, Hoenn, Needs your game file' })).toBeInTheDocument();
  expect(await screen.findByRole('button', { name: 'Set Up' })).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'View Game' }));
  expect(screen.getByRole('button', { name: 'Play' })).toBeDisabled();
  vi.mocked(chooseRom).mockResolvedValue(true);
  vi.mocked(gameFiles).mockResolvedValue({ s1: { file: 'emerald.gba', found: true, lastPlayed: null } });
  fireEvent.click(screen.getByRole('button', { name: 'Choose file…' }));
  await waitFor(() => expect(screen.getByRole('button', { name: 'Play' })).toBeEnabled());
});

it('reports play progress only from the host result', async () => {
  vi.mocked(gameFiles).mockResolvedValue({ s1: { file: 'emerald.gba', found: true, lastPlayed: 1 } });
  let finish!: (value: never) => void;
  vi.mocked(playGame).mockReturnValue(new Promise(resolve => { finish = resolve; }));
  render(<App />);
  fireEvent.click(await screen.findByRole('button', { name: 'Play' }));
  expect(await screen.findByText('Emerald is running')).toBeInTheDocument();
  expect(screen.queryByText(/Progress saved/)).not.toBeInTheDocument();
  finish({ outcome: 'updated', missing: [], message: null, state } as never);
  expect(await screen.findByText('Progress saved.')).toBeInTheDocument();
  expect(screen.queryByText('Emerald is running')).not.toBeInTheDocument();
  expect(playGame).toHaveBeenCalledWith('s1');
});

const platinum = { id: 'g1', title: 'POKEMON PL', console: 'Nintendo DS', format: 'nds', gameCode: 'CPUE', revision: 0, bytes: 1, path: '/games/platinum.nds', game: 'Platinum', found: true, saves: [] };
const firered = { ...platinum, id: 'g2', title: 'POKEMON FIRE', console: 'Game Boy Advance', format: 'gba', gameCode: 'BPRE', path: '/games/firered.gba', game: 'FireRed' };

it('adds a game file and shows it without inventing a save', async () => {
  state = { saves: [], bank: { boxCount: 1, entries: [] }, operations: [], needsAttention: false };
  vi.mocked(addGame).mockResolvedValue(platinum);
  vi.mocked(gameLibrary).mockResolvedValueOnce([]).mockResolvedValue([platinum]);
  render(<App />);
  fireEvent.click(await screen.findByRole('button', { name: 'Add a Game' }));
  expect(await screen.findByText('Added POKEMON PL.')).toBeInTheDocument();
  // No emulator for DS here, so it is listed honestly and not offered as playable.
  fireEvent.click(await screen.findByRole('button', { name: 'Platinum, new game, melonDS not installed' }));
  expect(screen.getByRole('button', { name: 'Start New Game' })).toBeDisabled();
  expect(calls('import_save')).toHaveLength(0);
});

it('adds a new playthrough only after its first save is reviewed', async () => {
  state = { saves: [], bank: { boxCount: 1, entries: [] }, operations: [], needsAttention: false };
  vi.mocked(gameLibrary).mockResolvedValue([firered]);
  vi.mocked(playNew).mockResolvedValueOnce({ outcome: 'none' });
  render(<App />);
  fireEvent.click(await screen.findByRole('button', { name: 'View Game' }));
  fireEvent.click(screen.getByRole('button', { name: 'Start New Game' }));
  expect(await screen.findByText('No in-game save was made, so nothing was added.')).toBeInTheDocument();
  vi.mocked(playNew).mockResolvedValueOnce({ outcome: 'saved', import: { token: 't9', filename: 'FireRed.sav', duplicate: false, review: { gameName: 'FireRed', trainer: 'RED' } } });
  vi.mocked(confirmImport).mockResolvedValue(state as never);
  fireEvent.click(screen.getByRole('button', { name: 'Start New Game' }));
  expect(await screen.findByRole('dialog', { name: 'Add save' })).toBeInTheDocument();
  expect(confirmImport).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole('button', { name: 'Add' }));
  await waitFor(() => expect(confirmImport).toHaveBeenCalledWith('t9', 'FireRed'));
});

it('offers a new game save again after its review was cancelled', async () => {
  state = { saves: [], bank: { boxCount: 1, entries: [] }, operations: [], needsAttention: false };
  vi.mocked(gameLibrary).mockResolvedValue([firered]);
  vi.mocked(newGameSaves).mockResolvedValue([{ id: 'abc-1', started: 1, trainer: 'RED' }]);
  vi.mocked(reviewNewGameSave).mockResolvedValue({ token: 't10', filename: 'FireRed.sav', duplicate: false, review: { gameName: 'FireRed', trainer: 'RED' } } as never);
  render(<App />);
  fireEvent.click(await screen.findByRole('button', { name: 'View Game' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Review…' }));
  expect(await screen.findByRole('dialog', { name: 'Add save' })).toBeInTheDocument();
  expect(reviewNewGameSave).toHaveBeenCalledWith(firered.id, 'abc-1');
  expect(confirmImport).not.toHaveBeenCalled();
});

it('installs every missing emulator from one confirmation', async () => {
  const emulator = (name: 'Azahar' | 'Eden') => ({ name, downloadable: true, purpose: name, consoles: [name], available: false, path: null, located: false,
    downloadUrl: '', flatpak: '', fullscreen: true, controller: 'Defaults.', isolation: 'Private.', gameplayVerifiedOn: [] });
  vi.mocked(setupStatus).mockResolvedValue({ completed: false, platform: 'macos', steamDeck: false, emulators: [emulator('Azahar'), emulator('Eden')] });
  vi.mocked(emulatorDownloadPlan).mockImplementation(async name => ({ name, method: 'download', file: `${name}.zip`, source: 'https://example.test', bytes: 1, check: 'size' }));
  vi.mocked(downloadEmulator).mockClear();
  vi.mocked(downloadEmulator).mockRejectedValueOnce('Offline.').mockResolvedValue({ installed: true, message: 'Eden is installed.' });
  render(<App />);
  await screen.findByRole('heading', { name: 'Set up Atlas' });
  // Next stays disabled until the emulator list has loaded.
  await waitFor(() => expect(screen.getByRole('button', { name: /Next/ })).toBeEnabled());
  fireEvent.click(screen.getByRole('button', { name: /Next/ }));
  fireEvent.click(await screen.findByRole('button', { name: 'Install all (2)' }));
  expect(await screen.findByRole('dialog', { name: 'Install 2 emulators' })).toBeInTheDocument();
  expect(downloadEmulator).not.toHaveBeenCalled();
  fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Install all' }));
  // One failure is reported and the next emulator is still installed.
  expect(await screen.findByText('Eden is installed.')).toBeInTheDocument();
  expect(screen.getByRole('alert')).toHaveTextContent('Azahar: ');
  expect(downloadEmulator).toHaveBeenCalledTimes(2);
});

it('summarises the selected Pokémon from the host and its own dry run', async () => {
  items = [{ ...item, changes: ['Held item goes to escrow.'] }];
  fireEvent.click(await openTransfer());
  const summary = await screen.findByRole('complementary', { name: 'Selected Pokémon' });
  expect(summary).toHaveTextContent('Eevee');
  expect(summary).toHaveTextContent('Lv. 20');
  expect(await screen.findByText('Held item goes to escrow.')).toBeInTheDocument();
  expect(calls('preview_batch')[0]![1]).toMatchObject({ saveId: 's1', expectedHash: 'abc', moves: [{ kind: 'deposit', box: 0, slot: 0 }] });
  expect(calls('apply_batch')).toHaveLength(0);
});

it('first run guides setup and adds nothing until the user confirms each game and save', async () => {
  const melon = { name: 'melonDS' as const, purpose: 'Nintendo DS', consoles: ['Nintendo DS'], available: false, path: null, located: false,
    downloadUrl: 'https://melonds.kuribo64.net/downloads.php', flatpak: 'net.kuribo64.melonDS', fullscreen: true,
    controller: 'Defaults.', isolation: 'Private settings per session.', gameplayVerifiedOn: [] };
  vi.mocked(setupStatus).mockResolvedValue({ completed: false, platform: 'macos', steamDeck: false, emulators: [melon] });
  vi.mocked(scanFolder).mockResolvedValue({ folder: '/Games', truncated: false, skipped: ['broken.gba: No supported game header'],
    games: [{ id: 'g0', file: 'FireRed.gba', title: 'POKEMON FIRE', console: 'Game Boy Advance', game: 'FireRed', inLibrary: false },
      { id: 'g1', file: 'Tetris.gb', title: 'TETRIS', console: 'Game Boy', game: null, inLibrary: false }],
    saves: [{ id: 's2', file: 'FireRed.sav', bytes: 131072, besideGame: 'FireRed' }] });
  vi.mocked(addScannedGames).mockResolvedValue({ added: [{ title: 'POKEMON FIRE' }], errors: [] });
  vi.mocked(reviewScannedSave).mockResolvedValue({ token: 't9', filename: 'FireRed.sav', duplicate: false, review: { gameName: 'FireRed / LeafGreen', trainer: 'RED' } });
  vi.mocked(confirmImport).mockResolvedValue(state as never);
  render(<App />);
  await screen.findByRole('heading', { name: 'Set up Atlas' });
  // The detected device is preselected; choosing another only changes the install guidance.
  await waitFor(() => expect(screen.getByRole('button', { name: /Mac/ }).getAttribute('aria-pressed')).toBe('true'));
  fireEvent.click(screen.getByRole('button', { name: /Steam Deck/ }));
  fireEvent.click(screen.getByRole('button', { name: /Next/ }));
  await screen.findByRole('heading', { name: 'Emulators for Steam Deck' });
  fireEvent.click(screen.getByRole('button', { name: /melonDS/ }));
  expect(screen.getByText('Not yet tested in play on any platform.')).toBeTruthy();
  expect(screen.getByText(/flatpak install flathub net\.kuribo64\.melonDS/)).toBeTruthy();
  // Download shows the file, source and size first; nothing is fetched until the user confirms.
  vi.mocked(emulatorDownloadPlan).mockResolvedValue({ name: 'melonDS', method: 'download', file: 'melonDS-1.1-macOS-universal.zip', version: '1.1',
    source: 'https://github.com/melonDS-emu/melonDS/releases/download/1.1/melonDS-1.1-macOS-universal.zip', bytes: 24378474,
    destination: '/Users/x/Applications/melonDS.app', check: 'SHA-256 published with the release' });
  // mockReset drops any one-time result left over from an earlier test.
  vi.mocked(downloadEmulator).mockReset().mockResolvedValue({ installed: true, message: 'melonDS is installed in your Applications folder.' });
  fireEvent.click(screen.getByRole('button', { name: 'Download' }));
  await screen.findByText('melonDS-1.1-macOS-universal.zip');
  expect(screen.getByText(/23\.2 MB/)).toBeTruthy();
  expect(downloadEmulator).not.toHaveBeenCalled();
  fireEvent.click(within(screen.getByRole('dialog', { hidden: true })).getByRole('button', { name: 'Download', hidden: true }));
  await screen.findByText('melonDS is installed in your Applications folder.');
  expect(downloadEmulator).toHaveBeenCalledWith('melonDS');
  fireEvent.click(screen.getByRole('button', { name: /Next/ }));
  fireEvent.click(await screen.findByRole('button', { name: /Choose folder…/ }));
  await screen.findByText('Games (2)');
  expect(screen.getByRole('button', { name: /FireRed/ }).getAttribute('aria-pressed')).toBe('true');
  expect(screen.getByRole('button', { name: /TETRIS/ }).getAttribute('aria-pressed')).toBe('false');
  // Only the recognised Pokémon game starts ticked, and nothing is added before Add.
  expect(addScannedGames).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole('button', { name: 'Add 1 to Library' }));
  await waitFor(() => expect(addScannedGames).toHaveBeenCalledWith(['g0']));
  await screen.findByText("Already in your Library");
  fireEvent.click(screen.getByRole('button', { name: 'Review…' }));
  await screen.findByText('FireRed / LeafGreen · Trainer RED');
  expect(confirmImport).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole('button', { name: 'Add' }));
  await waitFor(() => expect(confirmImport).toHaveBeenCalledWith('t9', 'FireRed'));
  await screen.findByRole('heading', { name: 'Games and saves' });
  fireEvent.click(screen.getByRole('button', { name: /Next/ }));
  await screen.findByText('POKEMON FIRE');
  expect(finishSetup).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole('button', { name: 'Finish setup' }));
  await waitFor(() => expect(finishSetup).toHaveBeenCalled());
});

it('confirms a transfer with the Poké Ball only after the host commits it', async () => {
  await review();
  expect(document.querySelector('.ball.catch')).toBeNull();
  fireEvent.click(screen.getByRole('button', { name: 'Move 1 Pokémon' }));
  expect(await screen.findByText('Moved 1 Pokémon.')).toBeInTheDocument();
  expect(document.querySelector('.ball.catch')).not.toBeNull();
});

it('filters the game library by console and offers no event a save cannot take', async () => {
  vi.mocked(gameLibrary).mockResolvedValue([platinum]);
  render(<App />);
  await screen.findByRole('button', { name: 'View Game' });
  fireEvent.click(screen.getByRole('button', { name: 'Games' }));
  fireEvent.click(await screen.findByRole('button', { name: /^DS/ }));
  expect(screen.getByRole('button', { name: /Platinum, new game/ })).toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /Emerald, Hoenn/ })).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Events' }));
  expect(await screen.findByText(/no ticket events for this game/)).toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /Activate/ })).not.toBeInTheDocument();
});

it('stages several chosen Pokémon together without calling the backend', async () => {
  fireEvent.click(await openTransfer());
  await screen.findByText('Can move to the Atlas Bank.');
  const checks = calls('preview_batch').length;
  fireEvent.click(screen.getByRole('button', { name: 'Select several' }));
  fireEvent.click(screen.getByRole('button', { name: 'Eevee, save slot 1' }));
  fireEvent.click(screen.getByRole('button', { name: 'Store 1 in the Bank' }));
  expect(await screen.findByRole('button', { name: 'Apply 1 move…' })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Eevee staged into Bank slot 1' })).toBeInTheDocument();
  expect(calls('preview_batch')).toHaveLength(checks);
  expect(calls('apply_batch')).toHaveLength(0);
});

it('counts the LivingDex only from Pokémon actually in the Bank', async () => {
  state = { saves, bank: { boxCount: 1, entries: [stored] }, operations: [], needsAttention: false };
  render(<App />);
  await screen.findByRole('button', { name: 'View Game' });
  fireEvent.click(screen.getByRole('button', { name: 'LivingDex' }));
  expect(await screen.findByText('1 of 1,025 species in your Bank')).toBeInTheDocument();
  expect(screen.getByRole('button', { name: '#0133 Eevee, in your Bank' })).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: '#0001, missing' }));
  expect(screen.getByText('· Not in your Bank yet.', { exact: false })).toBeInTheDocument();
});

it('shows only the ribbons, marks, title and origin mark the record holds', async () => {
  state = { saves, bank: { boxCount: 1, entries: [{ ...stored, atlasId: 'a1' }] }, operations: [], needsAttention: false };
  vi.mocked(pokemonProfile).mockResolvedValue({ ...mon, atlasId: 'a1', where: 'Atlas Bank, box 1', originalTrainer: 'TEST', ivs: [0, 0, 0, 0, 0, 0], evs: [0, 0, 0, 0, 0, 0],
    nature: 'Hardy', ability: 'Run Away', item: '', moves: [], stats: [], abilityEffect: '', moveDetails: [], journey: [],
    originGame: 'Sword', originMark: 'Gen8Galar', affixedRibbon: 'RibbonMarkLunchtime', notes: { favorite: false, protected: false, notes: '', tags: [], teams: [] },
    ribbonList: [{ id: 'RibbonCountG3Cool', name: 'Cool (G3)', isMark: false, earned: true, count: 2, obtainable: true },
      { id: 'RibbonMarkLunchtime', name: 'Lunchtime Mark', isMark: true, earned: true, count: null, obtainable: true },
      { id: 'RibbonChampionGalar', name: 'Galar Champion', isMark: false, earned: false, count: null, obtainable: false }] } as never);
  render(<App />);
  await screen.findByRole('button', { name: 'View Game' });
  fireEvent.click(screen.getByRole('button', { name: 'Pokémon' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Eevee, Bank slot 1' }));
  fireEvent.click(await screen.findByRole('button', { name: 'View Profile' }));
  // Origin game, origin mark and current location are three separate facts.
  expect(await screen.findByText('Galar Mark')).toBeInTheDocument();
  expect(screen.getByText('Sword')).toBeInTheDocument();
  expect(screen.getByText('Atlas Bank, box 1')).toBeInTheDocument();
  expect(screen.getByText('Eevee the Peckish')).toBeInTheDocument();
  fireEvent.click(screen.getByRole('tab', { name: 'Ribbons' }));
  expect(screen.getByRole('button', { name: 'Cool Ribbon, earned' })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Cool Ribbon Super, earned' })).toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /Cool Ribbon Hyper/ })).not.toBeInTheDocument();
  // Not earned and no longer obtainable: not offered as a goal.
  expect(screen.queryByRole('button', { name: /Galar Champion/ })).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Lunchtime Mark, earned' }));
  expect(screen.getByText('A mark for a peckish Pokémon.')).toBeInTheDocument();
  expect(screen.getByText(/Shown as its title/)).toBeInTheDocument();
});

it('releases from the Bank only after confirming, and can restore it', async () => {
  const releasedEntry = { id: 'r1', atlasId: 'a1', species: 133, speciesName: 'Eevee', nickname: 'EEVEE', level: 20, shiny: false, form: 0, gender: 0, generation: 3, sourceName: 'Hoenn', releasedUtc: '2026-11-28T00:00:00Z' };
  state = { saves, bank: { boxCount: 1, entries: [{ ...stored, atlasId: 'a1' }] }, released: [], operations: [], needsAttention: false };
  render(<App />);
  await screen.findByRole('button', { name: 'View Game' });
  fireEvent.click(screen.getByRole('button', { name: 'Pokémon' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Eevee, Bank slot 1' }));
  fireEvent.click(await screen.findByRole('button', { name: 'Release…' }));
  expect(await screen.findByRole('dialog', { name: 'Release Eevee' })).toBeInTheDocument();
  expect(calls('release_bank')).toHaveLength(0);
  state = { saves, bank: { boxCount: 1, entries: [] }, released: [releasedEntry], operations: [], needsAttention: false };
  fireEvent.click(screen.getByRole('button', { name: 'Release' }));
  expect(await screen.findByText(/Eevee was released/)).toBeInTheDocument();
  expect(calls('release_bank')).toHaveLength(1);
  expect(calls('release_bank')[0]![1]).toMatchObject({ bankIds: ['b1'] });
  fireEvent.click(screen.getByRole('button', { name: /Released/ }));
  fireEvent.click(await screen.findByRole('button', { name: 'Eevee, released' }));
  fireEvent.click(screen.getByRole('button', { name: 'Restore to the Bank' }));
  await waitFor(() => expect(calls('restore_released')).toHaveLength(1));
  expect(calls('restore_released')[0]![1]).toMatchObject({ releasedIds: ['r1'] });
  expect(calls('purge_released')).toHaveLength(0);
});

it('reviews a release from a save and applies exactly that reviewed request', async () => {
  fireEvent.click(await openTransfer());
  await screen.findByText('Can move to the Atlas Bank.');
  fireEvent.click(screen.getByRole('button', { name: 'Release…' }));
  await screen.findByRole('dialog', { name: 'Release Eevee' });
  await waitFor(() => expect(calls('preview_batch').some(([, p]) => (p as { moves: { kind: string }[] }).moves[0]!.kind === 'release')).toBe(true));
  expect(calls('apply_batch')).toHaveLength(0);
  await screen.findByText(/backs up this save first/);
  fireEvent.click(screen.getByRole('button', { name: 'Release' }));
  await waitFor(() => expect(calls('apply_batch')).toHaveLength(1));
  expect(calls('apply_batch')[0]![1]).toEqual({ operationId: 'op', saveId: 's1', expectedHash: 'abc', moves: [{ kind: 'release', box: 0, slot: 0 }] });
  expect(await screen.findByText(/Eevee was released/)).toBeInTheDocument();
});

it.each(['Dolphin', 'Azahar'] as const)('%s without an Atlas download offers its official site only', async name => {
  const consoleName = name === 'Dolphin' ? 'GameCube' : 'Nintendo 3DS';
  const emulator = { name, downloadable: false, purpose: consoleName, consoles: [consoleName], available: false, path: null, located: false,
    downloadUrl: 'https://example.invalid/download/', flatpak: 'test.emulator', fullscreen: true,
    controller: 'Defaults.', isolation: 'Its own settings folder.', gameplayVerifiedOn: [] };
  vi.mocked(setupStatus).mockResolvedValue({ completed: false, platform: 'macos', steamDeck: false, emulators: [emulator] });
  render(<App />);
  await screen.findByRole('heading', { name: 'Set up Atlas' });
  await waitFor(() => expect(screen.getByRole('button', { name: /Next/ })).toBeEnabled());
  fireEvent.click(screen.getByRole('button', { name: /Next/ }));
  fireEvent.click(await screen.findByRole('button', { name: new RegExp(name) }));
  expect(screen.getByText('Not yet tested in play on any platform.')).toBeTruthy();
  expect(screen.getByRole('button', { name: 'Official site' })).toBeTruthy();
  expect(screen.queryByRole('button', { name: 'Download' })).toBeNull();
});

it('Eden asks for the player’s own keys and firmware, and Atlas links to neither it nor them', async () => {
  const eden = { name: 'Eden' as const, downloadable: false, purpose: 'Nintendo Switch', consoles: ['Nintendo Switch'], available: false, path: null, located: false,
    downloadUrl: '', flatpak: '', fullscreen: true, controller: 'Defaults.', isolation: 'Add prod.keys from your own console.', gameplayVerifiedOn: [] };
  vi.mocked(setupStatus).mockResolvedValue({ completed: false, platform: 'macos', steamDeck: false, emulators: [eden] });
  render(<App />);
  await screen.findByRole('heading', { name: 'Set up Atlas' });
  await waitFor(() => expect(screen.getByRole('button', { name: /Next/ })).toBeEnabled());
  fireEvent.click(screen.getByRole('button', { name: /Next/ }));
  fireEvent.click(await screen.findByRole('button', { name: /Eden/ }));
  expect(screen.getByText(/your own console/)).toBeTruthy();
  expect(screen.queryByRole('button', { name: 'Download' })).toBeNull();
  expect(screen.queryByRole('button', { name: 'Official site' })).toBeNull();
});
