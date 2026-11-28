import { useEffect, useState, type CSSProperties, type ReactNode } from 'react';
import { Plus } from 'lucide-react';
import { loadGameIcon } from './api';

/** Each game's plastic: a light and a dark tone. */
type Look = [string, string];
const LOOKS: Record<string, Look> = {
  Emerald: ['#34d399', '#064e3b'], Ruby: ['#f87171', '#7f1d1d'], Sapphire: ['#60a5fa', '#1e3a8a'],
  FireRed: ['#fb923c', '#991b1b'], LeafGreen: ['#a3e635', '#14532d'],
  Red: ['#f87171', '#7f1d1d'], Blue: ['#60a5fa', '#1e3a8a'], Yellow: ['#fde047', '#a16207'],
  Gold: ['#fbbf24', '#78350f'], Silver: ['#cbd5e1', '#334155'], Crystal: ['#67e8f9', '#155e75'],
  Platinum: ['#c4b5fd', '#3b2f73'], Diamond: ['#7dd3fc', '#1e3a5f'], Pearl: ['#f9a8d4', '#6b2150'],
  HeartGold: ['#fcd34d', '#92400e'], SoulSilver: ['#e2e8f0', '#475569'],
  Black: ['#9ca3af', '#18181b'], White: ['#f5f5f4', '#78716c'], 'Black 2': ['#a1a1aa', '#1e1b4b'], 'White 2': ['#fafaf9', '#9f1239'],
  X: ['#38bdf8', '#0c4a6e'], Y: ['#fb7185', '#881337'], 'Omega Ruby': ['#ef4444', '#450a0a'], 'Alpha Sapphire': ['#3b82f6', '#172554'],
  Sun: ['#fdba74', '#9a3412'], Moon: ['#a78bfa', '#2e1065'], 'Ultra Sun': ['#f59e0b', '#7c2d12'], 'Ultra Moon': ['#e879f9', '#581c87'],
  "Let's Go Pikachu": ['#facc15', '#854d0e'], "Let's Go Eevee": ['#d6a26b', '#6b3f1d'],
  Sword: ['#22d3ee', '#164e63'], Shield: ['#f43f5e', '#7f1d1d'],
  'Brilliant Diamond': ['#93c5fd', '#1e3a8a'], 'Shining Pearl': ['#fbcfe8', '#831843'], 'Legends Arceus': ['#e7d7a8', '#57452a'],
  Scarlet: ['#f97316', '#7c2d12'], Violet: ['#c084fc', '#3b0764'],
};
// Names are matched like the icon files: case, spaces and punctuation are ignored.
const key = (name: string) => name.toLowerCase().replace(/[^a-z0-9]/g, '');
const BY_KEY = new Map(Object.entries(LOOKS).map(([name, look]) => [key(name), look]));
// "FireRed / LeafGreen" takes the first name's look.
export const lookFor = (game: string | null | undefined): Look => BY_KEY.get(key(game?.split('/')[0] ?? '')) ?? ['#818cf8', '#312e81'];

const icons = new Map<string, Promise<string | null>>();

/** The game's own art if Atlas has it, else the fallback the caller prints (never a stand-in drawing). */
export function GameIcon({ game, fallback }: { game: string | null | undefined; fallback: ReactNode }) {
  const [source, setSource] = useState<string | null>(null);
  const [pixel, setPixel] = useState(false);
  useEffect(() => {
    let live = true;
    setSource(null);
    if (!game) return;
    if (!icons.has(game)) icons.set(game, Promise.resolve(loadGameIcon(game)).catch(() => null));
    void icons.get(game)!.then(found => { if (live) setSource(found ?? null); });
    return () => { live = false; };
  }, [game]);
  return source
    ? <img className={pixel ? 'game-icon pixel' : 'game-icon'} src={source} alt="" draggable={false} onLoad={e => setPixel(e.currentTarget.naturalWidth <= 64)} />
    : <>{fallback}</>;
}

/** A game as a cartridge: a shell in the game's colour, grip ridges, and the game's art on the label. */
export function Cartridge({ game, blank }: { game?: string | null; blank?: boolean }) {
  const [light, dark] = lookFor(game);
  return <span className={blank ? 'cart blank' : 'cart'} style={blank ? undefined : { '--l': light, '--d': dark } as CSSProperties} aria-hidden="true">
    <span className="ridges" />
    <span className="label">{blank ? <img className="mark-on-label" src="/atlas-logo.png" alt="" />
      : <GameIcon game={game} fallback={<span className="sticker">{game}</span>} />}</span>
  </span>;
}

// Matches the games the native launcher accepts.
const MGBA = new Set(['Red', 'Blue', 'Yellow', 'Gold', 'Silver', 'Crystal', 'Ruby', 'Sapphire', 'Emerald', 'FireRed', 'LeafGreen']);
const MELONDS = new Set(['Diamond', 'Pearl', 'Platinum', 'HeartGold', 'SoulSilver', 'Black', 'White', 'Black 2', 'White 2']);
export type Emulators = { mgba: boolean; melonds: boolean };

/** Which emulator plays this game here, or why none can. */
export function emulatorFor(game: string | null | undefined, emulators: Emulators) {
  const names = game?.split('/').map(n => n.trim()) ?? [];
  if (names.length && names.every(n => MGBA.has(n))) return emulators.mgba ? 'mGBA' : 'mGBA not installed';
  if (names.length && names.every(n => MELONDS.has(n))) return emulators.melonds ? 'melonDS (experimental)' : 'melonDS not installed';
  return 'No emulator yet';
}
export const runnable = (runs: string) => runs === 'mGBA' || runs === 'melonDS (experimental)';

const relative = new Intl.RelativeTimeFormat(undefined, { numeric: 'auto' });
/** "2 hours ago", "yesterday", "3 weeks ago". */
export function playedAgo(at: number, now = Date.now()) {
  const minutes = Math.round((at - now) / 60000);
  for (const [unit, size] of [['week', 10080], ['day', 1440], ['hour', 60]] as const)
    if (Math.abs(minutes) >= size) return relative.format(Math.round(minutes / size), unit);
  return Math.abs(minutes) < 1 ? 'just now' : relative.format(minutes, 'minute');
}

type SaveLike = { id: string; name: string; game: string | null; session?: string | null };
type FileLike = { file: string | null; found: boolean; lastPlayed: number | null };

/** One short line of state under a game: only what the player needs to know. */
export function status(save: SaveLike, file: FileLike | undefined, emulator: Emulators) {
  if (save.session) return 'Session still open';
  const runs = emulatorFor(save.game, emulator);
  if (!runnable(runs)) return runs;
  if (!file?.found) return file?.file ? 'Game file missing' : 'Needs your game file';
  return file.lastPlayed ? `Played ${playedAgo(file.lastPlayed)}` : 'Ready to play';
}

/** A field in the game's own plastic with its cartridge seated in the slot. Without a game, a blank cartridge. */
export function ConsoleField({ game, label, children }: { game?: string | null; label: string; children: ReactNode }) {
  const [light, dark] = lookFor(game);
  return <section className={game === undefined ? 'console vacant' : 'console'} aria-label={label}
    style={game === undefined ? undefined : { '--l': light, '--d': dark } as CSSProperties}>
    <Cartridge key={game ?? ''} game={game} blank={game === undefined} />
    <div className="console-text">{children}</div>
  </section>;
}

/** A game standing on the shelf. The save name appears only to tell two of the same game apart. */
export function GameSlot({ save, saves, file, emulator, open }: {
  save: SaveLike; saves: SaveLike[]; file?: FileLike; emulator: Emulators; open: (id: string) => void;
}) {
  const twin = saves.filter(s => s.game === save.game).length > 1;
  const line = status(save, file, emulator);
  return <button className="slot" onClick={() => open(save.id)} aria-label={`${save.game}, ${save.name}, ${line}`}>
    <Cartridge game={save.game} /><span className="ledge" />
    <span className="title">{save.game}{twin && <small> · {save.name}</small>}</span>
    <small>{line}</small>
  </button>;
}

export function AddSlot({ busy, add }: { busy: boolean; add: () => void }) {
  return <button className="slot add" disabled={busy} onClick={add} aria-label="Add a game">
    <span className="cart blank"><span className="ridges" /><span className="label"><Plus size={26} /></span></span>
    <span className="ledge" /><span className="title">Add Game</span>
  </button>;
}

type RomLike = { id: string; title: string; game: string | null; found: boolean };
/** One line of state for a game file that has no save yet. */
export function newGameStatus(rom: RomLike, emulators: Emulators) {
  if (!rom.found) return 'Game file missing';
  if (!rom.game) return 'Not a game Atlas recognises';
  const runs = emulatorFor(rom.game, emulators);
  return runnable(runs) ? 'No save yet' : runs;
}

/** A game file on the shelf that has no playthrough yet. */
export function NewGameSlot({ rom, emulators, open }: { rom: RomLike; emulators: Emulators; open: (id: string) => void }) {
  const line = newGameStatus(rom, emulators);
  return <button className="slot" onClick={() => open(rom.id)} aria-label={`${rom.game ?? rom.title}, new game, ${line}`}>
    <Cartridge game={rom.game ?? rom.title} /><span className="ledge" />
    <span className="title">{rom.game ?? rom.title}</span>
    <small>{line}</small>
  </button>;
}
