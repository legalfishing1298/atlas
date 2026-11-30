/** What Atlas knows about each game for presentation, and what it can honestly say about playing it. */
import { isNative } from './api';

export type Emulators = { mgba: boolean; melonds: boolean; dolphin?: boolean; azahar?: boolean; eden?: boolean };

/** accent: the game's colour · mascot: its cover Pokémon (National Dex number) */
export type GameLook = { accent: string; deep: string; mascot: number; region: string; generation: number };
const g = (accent: string, deep: string, mascot: number, region: string, generation: number): GameLook =>
  ({ accent, deep, mascot, region, generation });
export const LOOKS: Record<string, GameLook> = {
  Red: g('#d9483b', '#5f1610', 6, 'Kanto', 1), Blue: g('#3f77d6', '#13295c', 9, 'Kanto', 1), Yellow: g('#e0ad12', '#5c4204', 25, 'Kanto', 1),
  Gold: g('#c99422', '#533a07', 250, 'Johto', 2), Silver: g('#8d9bb0', '#2b3444', 249, 'Johto', 2), Crystal: g('#35a9c4', '#0d4250', 245, 'Johto', 2),
  Ruby: g('#cf3f45', '#561014', 383, 'Hoenn', 3), Sapphire: g('#3567c8', '#10255a', 382, 'Hoenn', 3), Emerald: g('#1f9d6b', '#07402b', 384, 'Hoenn', 3),
  FireRed: g('#e0622c', '#65230a', 6, 'Kanto', 3), LeafGreen: g('#5ea63a', '#1f4210', 3, 'Kanto', 3),
  Diamond: g('#5d8fd0', '#1b3356', 483, 'Sinnoh', 4), Pearl: g('#c9729c', '#521f3a', 484, 'Sinnoh', 4), Platinum: g('#8b8794', '#3a2329', 487, 'Sinnoh', 4),
  HeartGold: g('#cf9a1f', '#573a05', 250, 'Johto', 4), SoulSilver: g('#8a9ab3', '#28344a', 249, 'Johto', 4),
  Black: g('#55565c', '#17181b', 643, 'Unova', 5), White: g('#a9a7a0', '#45433d', 644, 'Unova', 5),
  'Legends Z-A': g('#3f9c86', '#0e332b', 718, 'Kalos', 9),
  Colosseum: g('#b4552a', '#3d1708', 197, 'Orre', 3), 'XD: Gale of Darkness': g('#6b4aa8', '#1d1238', 249, 'Orre', 3),
  'Black 2': g('#4a4f63', '#14172a', 646, 'Unova', 5), 'White 2': g('#b0a3a6', '#4a3137', 646, 'Unova', 5),
  X: g('#2b82c9', '#0a2f53', 716, 'Kalos', 6), Y: g('#cc3d57', '#52101f', 717, 'Kalos', 6),
  'Omega Ruby': g('#c9362f', '#4a0c0a', 383, 'Hoenn', 6), 'Alpha Sapphire': g('#2f6fcf', '#0e2459', 382, 'Hoenn', 6),
  Sun: g('#e8852a', '#6a2c06', 791, 'Alola', 7), Moon: g('#6d62c4', '#221a55', 792, 'Alola', 7),
  'Ultra Sun': g('#d97414', '#5c2503', 800, 'Alola', 7), 'Ultra Moon': g('#8a4fc0', '#2f0f52', 800, 'Alola', 7),
  "Let's Go Pikachu": g('#d9a80f', '#5a4103', 25, 'Kanto', 7), "Let's Go Eevee": g('#a9743f', '#432a12', 133, 'Kanto', 7),
  Sword: g('#2a9fc0', '#0b3b4a', 888, 'Galar', 8), Shield: g('#c43a60', '#4d0f22', 889, 'Galar', 8),
  'Brilliant Diamond': g('#4f8fd6', '#142f5a', 483, 'Sinnoh', 8), 'Shining Pearl': g('#d073a4', '#551d3c', 484, 'Sinnoh', 8),
  'Legends Arceus': g('#a58a52', '#40321a', 493, 'Hisui', 8),
  Scarlet: g('#d9541f', '#5c1c06', 1007, 'Paldea', 9), Violet: g('#7f49b8', '#2c124a', 1008, 'Paldea', 9),
};
// Names are matched like the icon files: case, spaces and punctuation are ignored.
const key = (name: string) => name.toLowerCase().replace(/[^a-z0-9]/g, '');
// PKHeX's shorter names.
const ALIASES: Record<string, string> = { xd: 'xdgaleofdarkness' };
/** "FireRed / LeafGreen" takes the first name; punctuation is ignored. */
export const gameKey = (game: string | null | undefined) => {
  const k = key(game?.split('/')[0] ?? '');
  return ALIASES[k] ?? k;
};
const BY_KEY = new Map(Object.entries(LOOKS).map(([name, look]) => [key(name), look]));
/** A pair takes the first name's look. Unknown games have none. */
export const knownLook = (game: string | null | undefined) => BY_KEY.get(gameKey(game));
export const lookFor = (game: string | null | undefined): GameLook =>
  knownLook(game) ?? { accent: '#6d6a86', deep: '#26243a', mascot: 0, region: '', generation: 0 };

const MGBA = new Set(['Red', 'Blue', 'Yellow', 'Gold', 'Silver', 'Crystal', 'Ruby', 'Sapphire', 'Emerald', 'FireRed', 'LeafGreen']);
const MELONDS = new Set(['Diamond', 'Pearl', 'Platinum', 'HeartGold', 'SoulSilver', 'Black', 'White', 'Black 2', 'White 2']);
const DOLPHIN = new Set(['Colosseum', 'XD: Gale of Darkness']);
// Switch names carry punctuation ("Let's Go, Pikachu!"), so they are matched like the looks.
const EDEN = new Set(["Let's Go Pikachu", "Let's Go Eevee", 'Sword', 'Shield', 'Brilliant Diamond', 'Shining Pearl', 'Legends Arceus', 'Scarlet', 'Violet', 'Legends Z-A']
  .map(n => n.toLowerCase().replace(/[^a-z0-9]/g, '')));
const onSwitch = (name: string) => EDEN.has(name.toLowerCase().replace(/[^a-z0-9]/g, ''));
const AZAHAR = new Set(['X', 'Y', 'Omega Ruby', 'Alpha Sapphire', 'Sun', 'Moon', 'Ultra Sun', 'Ultra Moon']);

export type ConsoleId = 'GB' | 'GBA' | 'GC' | 'DS' | '3DS' | 'Switch' | 'Other';
export const CONSOLE_NAMES: Record<ConsoleId, string> = { GB: 'Game Boy', GBA: 'Game Boy Advance', GC: 'GameCube', DS: 'Nintendo DS', '3DS': 'Nintendo 3DS', Switch: 'Nintendo Switch', Other: 'Other' };
/** The console a game came out on, from its name. */
export function consoleOf(game: string | null | undefined): ConsoleId {
  const name = game?.split('/')[0]?.trim() ?? '';
  if (MELONDS.has(name)) return 'DS';
  if (DOLPHIN.has(name)) return 'GC';
  if (AZAHAR.has(name)) return '3DS';
  if (onSwitch(name)) return 'Switch';
  if (!MGBA.has(name)) return 'Other';
  const generation = lookFor(name).generation;
  return generation === 3 ? 'GBA' : 'GB';
}

/** Which emulator plays this game here, or why none can. */
export function emulatorFor(game: string | null | undefined, emulators: Emulators) {
  const names = game?.split('/').map(n => n.trim()) ?? [];
  // The iPhone app has emulators built in or not at all; it never suggests installing one.
  const missing = (name: string) => (isNative() ? 'Play not on iPhone yet' : `${name} not installed`);
  if (names.length && names.every(n => MGBA.has(n))) return emulators.mgba ? 'mGBA' : missing('mGBA');
  if (names.length && names.every(n => MELONDS.has(n))) return emulators.melonds ? 'melonDS (experimental)' : missing('melonDS');
  if (names.length && names.every(n => DOLPHIN.has(n))) return emulators.dolphin ? 'Dolphin (experimental)' : missing('Dolphin');
  if (names.length && names.every(n => AZAHAR.has(n))) return emulators.azahar ? 'Azahar (experimental)' : missing('Azahar');
  if (names.length && names.every(onSwitch)) return emulators.eden ? 'Eden (experimental)' : missing('Eden');
  return 'No emulator yet';
}
export const runnable = (runs: string) => runs === 'mGBA' || runs === 'melonDS (experimental)' || runs === 'Dolphin (experimental)' || runs === 'Azahar (experimental)' || runs === 'Eden (experimental)';

const relative = new Intl.RelativeTimeFormat(undefined, { numeric: 'auto' });
/** "2 hours ago", "yesterday", "3 weeks ago". */
export function playedAgo(at: number, now = Date.now()) {
  const minutes = Math.round((at - now) / 60000);
  for (const [unit, size] of [['week', 10080], ['day', 1440], ['hour', 60]] as const)
    if (Math.abs(minutes) >= size) return relative.format(Math.round(minutes / size), unit);
  return Math.abs(minutes) < 1 ? 'just now' : relative.format(minutes, 'minute');
}

type SaveLike = { game: string | null; session?: string | null };
type FileLike = { file: string | null; found: boolean; lastPlayed: number | null };
/** One short line of state under a game: only what the player needs to know. */
export function status(save: SaveLike, file: FileLike | undefined, emulator: Emulators) {
  if (save.session) return 'Session still open';
  const runs = emulatorFor(save.game, emulator);
  if (!runnable(runs)) return runs;
  if (!file?.found) return file?.file ? 'Game file missing' : 'Needs your game file';
  return file.lastPlayed ? `Played ${playedAgo(file.lastPlayed)}` : 'Ready to play';
}

type RomLike = { game: string | null; found: boolean };
/** One line of state for a game file that has no save yet. */
export function newGameStatus(rom: RomLike, emulators: Emulators) {
  if (!rom.found) return 'Game file missing';
  if (!rom.game) return 'Not a game Atlas recognises';
  const runs = emulatorFor(rom.game, emulators);
  return runnable(runs) ? 'No save yet' : runs;
}

export const TYPE_COLORS: Record<string, string> = {
  Normal: '#6f6f5c', Fire: '#c4531a', Water: '#2f6fd0', Electric: '#8f6b00', Grass: '#2f7d32', Ice: '#1f7f86', Fighting: '#a83228',
  Poison: '#7d3b8f', Ground: '#8c6422', Flying: '#5f62b8', Psychic: '#c2366a', Bug: '#5f7311', Rock: '#7d6a2a', Ghost: '#574a86',
  Dragon: '#5634c9', Dark: '#4f4038', Steel: '#4f7184', Fairy: '#a9468a',
};
export const genderMark = (gender: number | undefined) => (gender === 0 ? '♂' : gender === 1 ? '♀' : '');
export const dexNumber = (species: number) => `#${String(species).padStart(4, '0')}`;
