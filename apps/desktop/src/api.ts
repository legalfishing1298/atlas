import { invoke as tauriInvoke, isTauri } from '@tauri-apps/api/core';
import { getCurrentWindow } from '@tauri-apps/api/window';
import { listen } from '@tauri-apps/api/event';

/**
 * The iPhone app (apps/ios) has no Tauri: the same commands go to its in-process host through a WebKit message
 * handler that replies with `{ok, result | error}` JSON. Desktop always takes the Tauri path, unchanged.
 */
type NativeBridge = { postMessage(body: string): Promise<unknown> };
const nativeBridge = (): NativeBridge | undefined =>
  (globalThis as { webkit?: { messageHandlers?: { atlas?: NativeBridge } } }).webkit?.messageHandlers?.atlas;
/** True inside the iPhone app. */
export const isNative = () => !isTauri() && !!nativeBridge();
async function invoke<T>(command: string, args: Record<string, unknown> = {}): Promise<T> {
  if (isTauri()) return tauriInvoke<T>(command, args);
  const bridge = nativeBridge();
  if (!bridge) throw new Error('Open Atlas with npm run dev. The browser cannot reach your collection.');
  const reply = JSON.parse(String(await bridge.postMessage(JSON.stringify({ command, args })))) as { ok: boolean; result?: T; error?: string };
  if (!reply.ok) throw new Error(reply.error ?? 'Atlas could not complete this.');
  return reply.result as T;
}

export type Save = { id: string; name: string; filename: string; session?: 'playing' | 'refused' | null; game: string | null; generation: number | null; trainer: string | null };
export type BankEntry = { id: string; atlasId?: string | null; protected?: boolean; box: number; slot: number; species: number; form: number; gender: number; speciesName: string; nickname: string; level: number; shiny: boolean; generation: number; sourceName: string; addedUtc: string };
export type Operation = { id: string; kind: 'deposit' | 'withdraw' | 'update' | 'release' | 'bank-release' | 'restore' | 'purge' | 'event'; status: 'prepared' | 'committed' | 'aborted' | 'conflict'; at: string; speciesName: string; saveName: string | null; eventTitle?: string | null };
/** A Pokémon the player released; kept until restored or emptied. */
export type ReleasedEntry = { id: string; atlasId?: string | null; species: number; speciesName: string; nickname: string; level: number; shiny: boolean; form: number; gender: number; generation: number; sourceName: string; releasedUtc: string };
export type GameEvent = { id: string; title: string; destination: string; unlocks: string; history: string; distributed: boolean; needsItem: boolean;
  state: 'NotEnabled' | 'Partial' | 'Enabled' | 'Used' | 'Completed'; prerequisite: string | null; refusal: string | null };
export type SaveEvents = { saveId: string; hash: string; events: GameEvent[]; history: { id: string; eventId: string; title: string; at: string }[] };
export type State = { saves: Save[]; bank: { boxCount: number; entries: BankEntry[] }; released?: ReleasedEntry[]; operations: Operation[]; needsAttention: boolean };
export type Pokemon = {
  slot: number; species: number; form: number; gender: number; speciesName: string; nickname: string; level: number; shiny: boolean;
  originalTrainer: string; ivs: number[]; evs: number[]; nature: string; ability: string; item: string; moves: string[];
  /** Read-only facts PKForge decodes; empty or 0 where the format does not record them. */
  types?: string[]; ball?: string; originGame?: string; metLocation?: string; metLevel?: number; metDate?: string;
  fatefulEncounter?: boolean; ribbons?: number; marks?: number;
  /** PKHeX's origin mark name ("GameBoy", "Gen8Galar"), empty when the games show none. Never derived from the current game. */
  originMark?: string; ballId?: number; heldItemId?: number; affixedRibbon?: string | null;
  earned?: { id: string; isMark: boolean; count: number | null }[];
  /** Set on boxed save records Atlas recognises. */
  atlasId?: string | null; protected?: boolean;
};
export type Journey = { at: string; kind: 'deposit' | 'withdraw'; saveName: string | null };
export type BankFacts = Pokemon & { atlasId: string | null; journey: Journey[] };
export type SaveBox = { index: number; name: string; slotCount: number; pokemon: Pokemon[] };
export type SaveContents = { saveId: string; hash: string; readOnlyReason: string | null; boxes: SaveBox[] };
export type Backup = { backupId: string; createdUtc: string; changeDescription: string | null };
/** A requested move. A deposit leaves save (box, slot); a withdrawal fills it from the Bank. */
export type Move = { kind: 'deposit' | 'withdraw' | 'release'; box: number; slot: number; bankId?: string; bankBox?: number; bankSlot?: number };
export type BatchItem = { move: Move; speciesName: string; nickname: string; refusal: string | null; returning: boolean; changes: string[]; warnings: string[]; backwards: boolean; legality: string | null };
export type BatchPlan = { operationId: string; saveId: string; expectedHash: string; items: BatchItem[] };
export type ImportPreview = { token: string; filename: string; duplicate: boolean; review: { gameName: string; trainer: string } };
export type SpritePack = { configured: boolean; name: string | null };

export function request<T>(method: string, payload: object = {}): Promise<T> {
  if (!isTauri() && !nativeBridge()) return Promise.reject(new Error('Open Atlas with npm run dev. The browser cannot reach your collection.'));
  return invoke<T>('atlas_request', { method, payload });
}
export const prepareImport = () => invoke<ImportPreview | null>('prepare_save_import');
export const confirmImport = (token: string, name: string) => invoke<State>('confirm_save_import', { token, name });
export const cancelImport = (token: string) => invoke<void>('cancel_save_import', { token });
export const exportSave = (saveId: string, suggestedName: string) =>
  invoke<{ filename: string } | null>('export_save', { saveId, suggestedName });
export type UpdatePreview = { token: string; filename: string; missing: string[]; boxedBefore: number; boxedAfter: number };
export const prepareUpdate = (saveId: string) => invoke<UpdatePreview | null>('prepare_save_update', { saveId });
export const confirmUpdate = (token: string) => invoke<State>('confirm_save_update', { token });
export const spritePackStatus = () => invoke<SpritePack>('sprite_pack_status');
export const chooseSpritePack = () => invoke<SpritePack | null>('configure_sprite_pack');
export const loadSprite = (look: { species: number; form: number; shiny: boolean; gender: number }) =>
  invoke<{ source: string; exact: boolean } | null>('pokemon_sprite', look);

export type GameFile = { file: string | null; found: boolean; lastPlayed: number | null };
export type PlayResult = { outcome: 'updated' | 'unchanged' | 'refused'; missing: string[]; message: string | null; state: State };
export const emulatorStatus = () => invoke<{ available: boolean; name: string; adapters?: { name: string; available: boolean; path?: string | null }[] }>('emulator_status');
export const gameFiles = () => invoke<Record<string, GameFile>>('games');
export const chooseRom = (saveId: string) => invoke<boolean>('choose_rom', { saveId });
export const playGame = (saveId: string) => invoke<PlayResult>('play', { saveId });
export const finishSession = (saveId: string) => invoke<PlayResult>('finish_session', { saveId });
export const discardSession = (saveId: string) => invoke<State>('discard_session', { saveId });
export const setFullscreen = (on: boolean) =>
  isTauri() ? getCurrentWindow().setFullscreen(on) : Promise.reject(new Error('Atlas is always full screen on iPhone.'));
export const isFullscreen = () => (isTauri() ? getCurrentWindow().isFullscreen() : Promise.resolve(true));
/** A PokéSprite icon mapped by the host (see src-tauri/src/pokesprite.rs), or null when there is none. */
export const pokespriteIcon = (kind: string, key: string) => invoke<string | null>('pokesprite_icon', { kind, key });
export const loadGameIcon = (game: string) => invoke<string | null>('game_icon', { game });

/** A game file in the library, independent of any save. `saves` are managed saves that play from it. */
export type LibraryGame = {
  id: string; title: string; console: string; format: string; gameCode: string; revision: number; bytes: number; path: string;
  game: string | null; found: boolean; saves: string[];
};
export type NewGameResult = { outcome: 'none' } | { outcome: 'saved'; import: ImportPreview };
export type Emulators = { mgba: boolean; melonds: boolean; dolphin?: boolean; azahar?: boolean; eden?: boolean };
export const addGame = () => invoke<LibraryGame | null>('add_game');
export const gameLibrary = () => invoke<LibraryGame[]>('game_library');
export const playNew = (gameId: string) => invoke<NewGameResult>('play_new', { gameId });
/** A new game's save that was reviewed but not added; Atlas keeps the file. */
export type WaitingSave = { id: string; started: number; trainer: string };
export const newGameSaves = (gameId: string) => invoke<WaitingSave[]>('new_game_saves', { gameId });
export const reviewNewGameSave = (gameId: string, id: string) => invoke<ImportPreview>('review_new_game_save', { gameId, id });
/** Game files dropped on the window are registered by the host, which reports here. */
export const onGamesAdded = (handle: (result: { added: { title: string }[]; errors: string[] }) => void) =>
  isTauri() ? listen<{ added: { title: string }[]; errors: string[] }>('atlas:games-added', e => handle(e.payload)) : Promise.resolve(() => {});
/** Controller state read by the host on Linux, where the webview may have no Gamepad API. */
export type NativePad = { buttons: boolean[]; axes: [number, number] };
export const onNativeGamepad = (handle: (pad: NativePad) => void) =>
  isTauri() ? listen<NativePad>('atlas:gamepad', e => handle(e.payload)) : Promise.resolve(() => {});
export const onDropHover = (handle: (over: boolean) => void) =>
  isTauri() ? listen<boolean>('atlas:drop-hover', e => handle(e.payload)) : Promise.resolve(() => {});

/** Atlas-only notes about one permanent Pokémon. Protected Pokémon are refused by the host's transfer checks. */
export type PokemonNotes = { favorite: boolean; protected: boolean; notes: string; tags: string[]; teams: string[] };
export const pokemonNotes = (atlasId: string) => request<PokemonNotes>('pokemon_notes', { atlasId });
export const setPokemonNotes = (atlasId: string, notes: PokemonNotes) => request<PokemonNotes>('set_pokemon_notes', { atlasId, notes });

/** One permanent Pokémon wherever it is now. Read-only; the journey is only what Atlas observed. */
export type PokemonProfile = Pokemon & {
  atlasId: string; where: string; stats: number[]; abilityEffect: string;
  moveDetails: { id: number; name: string; type: string; category: string; power: number; accuracy: number; pp: number; effect: string }[];
  ribbonList: { id: string; name: string; isMark: boolean; earned: boolean; count: number | null; obtainable: boolean }[];
  journey: { at: string; kind: 'registered' | 'deposit' | 'withdraw' | 'update' | 'release' | 'bank-release' | 'restore'; saveName: string | null; game: string | null }[];
  /** Where it is now, so the right action is offered. */
  place?: { kind: 'bank'; id: string } | { kind: 'released'; id: string } | { kind: 'save'; saveId: string; box: number; slot: number; hash: string };
  notes: PokemonNotes;
};
export const pokemonProfile = (atlasId: string) => request<PokemonProfile>('pokemon_profile', { atlasId });

/** Opens the system picker so the user can point Atlas at an emulator wherever it is installed. */
export const locateEmulator = (name: SetupEmulator['name']) => invoke<boolean>('locate_emulator', { name });

/** Atlas's own Eden. The host opens the pickers; the page never sees a key or a path. */
export type EdenStatus = { keys: boolean; firmware: number; profile: boolean; firmwareVersion?: string; appleSilicon?: boolean };
export const edenStatus = () => invoke<EdenStatus>('eden_status');
export const importEdenKeys = () => invoke<boolean>('import_eden_keys');
/** `zip` picks a .zip instead of a folder (desktop; the iPhone picker offers both at once). */
export const importEdenFirmware = (zip = false) => invoke<boolean>('import_eden_firmware', { zip });
export const openEden = () => invoke<void>('open_eden');

/** First-run setup. The host finds emulators and lists what a chosen folder holds; it installs and adds nothing by itself. */
export type SetupEmulator = {
  name: 'mGBA' | 'melonDS' | 'Dolphin' | 'Azahar' | 'Eden'; downloadable?: boolean; purpose: string; consoles: string[]; available: boolean; path: string | null; located: boolean;
  downloadUrl: string; flatpak: string; fullscreen: boolean; controller: string; isolation: string; gameplayVerifiedOn: string[];
};
export type SetupStatus = { completed: boolean; platform: 'macos' | 'windows' | 'linux'; steamDeck: boolean; emulators: SetupEmulator[] };
export type ScannedGame = { id: string; file: string; title: string; console: string; game: string | null; inLibrary: boolean };
export type ScannedSave = { id: string; file: string; bytes: number; besideGame: string | null };
export type FolderScan = { folder: string; games: ScannedGame[]; saves: ScannedSave[]; skipped: string[]; truncated: boolean };
export const setupStatus = () => invoke<SetupStatus>('setup_status');
export const finishSetup = () => invoke<void>('finish_setup');
export const openDownloadPage = (name: string) => invoke<void>('open_download_page', { name });
export const scanFolder = () => invoke<FolderScan | null>('scan_folder');
export const addScannedGames = (ids: string[]) => invoke<{ added: { title: string }[]; errors: string[] }>('add_scanned_games', { ids });
/** Same review as Import a Save; confirm with `confirmImport`. */
export const reviewScannedSave = (id: string) => invoke<ImportPreview>('review_scanned_save', { id });
/** What a download would fetch and where it goes, for the user to confirm first. */
export type DownloadPlan = {
  name: string; method: 'download' | 'flatpak'; file: string; source: string; bytes: number | null;
  destination?: string; command?: string; check: string; installer?: boolean; version?: string;
};
export const emulatorDownloadPlan = (name: string) => invoke<DownloadPlan>('emulator_download_plan', { name });
/** Resolves only after the host finds the installed emulator (or opens the official installer). */
export const downloadEmulator = (name: string) => invoke<{ installed: boolean; message: string }>('download_emulator', { name });
