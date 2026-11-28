import { useEffect, useId, useState, type CSSProperties, type ReactNode } from 'react';
import { loadGameIcon } from './api';

/** Original artwork drawn for Atlas. No official game art or logos. */
type Look = [string, string, 'gem' | 'flame' | 'leaf' | 'drop' | 'orb' | 'star'];
const LOOKS: Record<string, Look> = {
  Emerald: ['#34d399', '#064e3b', 'gem'], Ruby: ['#f87171', '#7f1d1d', 'gem'], Sapphire: ['#60a5fa', '#1e3a8a', 'gem'],
  FireRed: ['#fb923c', '#991b1b', 'flame'], LeafGreen: ['#a3e635', '#14532d', 'leaf'],
  Red: ['#f87171', '#7f1d1d', 'orb'], Blue: ['#60a5fa', '#1e3a8a', 'drop'], Yellow: ['#fde047', '#a16207', 'star'],
  Gold: ['#fbbf24', '#78350f', 'star'], Silver: ['#cbd5e1', '#334155', 'star'], Crystal: ['#67e8f9', '#155e75', 'gem'],
  Platinum: ['#c4b5fd', '#3b2f73', 'orb'], Diamond: ['#7dd3fc', '#1e3a5f', 'gem'], Pearl: ['#f9a8d4', '#6b2150', 'orb'],
  HeartGold: ['#fcd34d', '#92400e', 'star'], SoulSilver: ['#e2e8f0', '#475569', 'star'],
  Black: ['#9ca3af', '#18181b', 'orb'], White: ['#f5f5f4', '#78716c', 'orb'], 'Black 2': ['#a1a1aa', '#1e1b4b', 'orb'], 'White 2': ['#fafaf9', '#9f1239', 'orb'],
  X: ['#38bdf8', '#0c4a6e', 'star'], Y: ['#fb7185', '#881337', 'star'], 'Omega Ruby': ['#ef4444', '#450a0a', 'gem'], 'Alpha Sapphire': ['#3b82f6', '#172554', 'gem'],
  Sun: ['#fdba74', '#9a3412', 'orb'], Moon: ['#a78bfa', '#2e1065', 'orb'], 'Ultra Sun': ['#f59e0b', '#7c2d12', 'orb'], 'Ultra Moon': ['#e879f9', '#581c87', 'orb'],
  "Let's Go Pikachu": ['#facc15', '#854d0e', 'star'], "Let's Go Eevee": ['#d6a26b', '#6b3f1d', 'star'],
  Sword: ['#22d3ee', '#164e63', 'star'], Shield: ['#f43f5e', '#7f1d1d', 'star'],
  'Brilliant Diamond': ['#93c5fd', '#1e3a8a', 'gem'], 'Shining Pearl': ['#fbcfe8', '#831843', 'orb'], 'Legends Arceus': ['#e7d7a8', '#57452a', 'orb'],
  Scarlet: ['#f97316', '#7c2d12', 'orb'], Violet: ['#c084fc', '#3b0764', 'orb'],
};
// Names are matched like the icon files: case, spaces and punctuation are ignored.
const key = (name: string) => name.toLowerCase().replace(/[^a-z0-9]/g, '');
const BY_KEY = new Map(Object.entries(LOOKS).map(([name, look]) => [key(name), look]));
// "FireRed / LeafGreen" takes the first name's look.
export const lookFor = (game: string | null | undefined): Look => BY_KEY.get(key(game?.split('/')[0] ?? '')) ?? ['#818cf8', '#312e81', 'orb'];

const SHAPES = {
  gem: <path d="M50 18 78 36v28L50 82 22 64V36Z M50 18v64 M22 36l28 14 28-14" />,
  flame: <path d="M52 16c4 16 24 24 24 44a26 26 0 0 1-52 0c0-12 8-18 12-26 2 8 6 11 10 12-3-11 0-21 6-30Z" />,
  leaf: <path d="M78 22C42 22 22 40 26 72c30 6 52-14 52-50ZM28 78l32-34" />,
  drop: <path d="M50 16c14 20 24 32 24 46a24 24 0 0 1-48 0c0-14 10-26 24-46Z" />,
  orb: <><circle cx="50" cy="50" r="28" /><path d="M24 40c18 10 34 10 52 0 M24 62c18 10 34 10 52 0" /></>,
  star: <path d="m50 18 9 22 24 2-18 16 6 24-21-13-21 13 6-24-18-16 24-2Z" />,
};

const icons = new Map<string, Promise<string | null>>();

/** The user's own icon for this game if they installed one, else Atlas's drawing. */
export function GameIcon({ game, fallback }: { game: string | null | undefined; fallback?: ReactNode }) {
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
    : fallback ?? <DrawnIcon game={game} />;
}

function DrawnIcon({ game }: { game: string | null | undefined }) {
  const [light, dark, shape] = lookFor(game);
  return <svg className="game-icon" viewBox="0 0 100 100" aria-hidden="true">
    <rect width="100" height="100" rx="23" fill={dark} />
    <g fill={light} fillOpacity=".28" stroke={light} strokeWidth="3.5" strokeLinejoin="round" strokeLinecap="round">{SHAPES[shape]}</g>
  </svg>;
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

/** The hero backdrop: a night landscape tinted by the featured game. */
export function Backdrop({ game }: { game?: string | null }) {
  const id = useId();
  const [light, dark] = lookFor(game);
  return <svg className="backdrop" viewBox="0 0 1200 480" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
    <defs>
      <linearGradient id={`${id}s`} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor={dark} /><stop offset="1" stopColor="#0b0b12" /></linearGradient>
      <radialGradient id={`${id}g`}><stop offset="0" stopColor={light} stopOpacity=".9" /><stop offset="1" stopColor={light} stopOpacity="0" /></radialGradient>
    </defs>
    <rect width="1200" height="480" fill={`url(#${id}s)`} />
    <circle cx="850" cy="190" r="300" fill={`url(#${id}g)`} />
    <circle cx="850" cy="170" r="74" fill="#fff" opacity=".85" />
    <path d="M520 380 800 130l40 36 34-18 300 232Z" fill={dark} opacity=".92" />
    <path d="m800 130-70 62 40-10 22 30 34-30 36 20 12-36Z" fill="#fff" opacity=".7" />
    <path d="M0 360c160-90 300-20 440-10s240-80 420-40 240 10 340-20v190H0Z" fill="#12121c" opacity=".85" />
    <path d="M0 420c220-60 420 30 640 0s380-50 560-10v70H0Z" fill="#0b0b12" />
    <g fill="#fff">{[[620, 70], [700, 130], [980, 60], [1060, 150], [560, 190], [1130, 90], [900, 40]].map(([x, y]) => <circle key={x} cx={x} cy={y} r="2" opacity=".8" />)}</g>
  </svg>;
}

// Matches the games the native launcher accepts.
const MGBA = new Set(['Red', 'Blue', 'Yellow', 'Gold', 'Silver', 'Crystal', 'Ruby', 'Sapphire', 'Emerald', 'FireRed', 'LeafGreen']);

export const emulatorFor = (game: string | null | undefined, installed: boolean) =>
  !game?.split('/').some(name => MGBA.has(name.trim())) ? 'No emulator yet' : installed ? 'mGBA' : 'mGBA not installed';

/** Icon, game name and emulator. The save name appears only when it is needed to tell two apart. */
export function GameTile({ save, saves, emulator, open }: {
  save: { id: string; name: string; game: string | null }; saves: { game: string | null }[]; emulator: boolean; open: (id: string) => void;
}) {
  const runs = emulatorFor(save.game, emulator);
  const twin = saves.filter(s => s.game === save.game).length > 1;
  return <button className="app" onClick={() => open(save.id)} aria-label={`${save.game}, ${save.name}, ${runs}`}>
    <GameIcon game={save.game} /><span>{save.game}</span><small>{runs}</small>{twin && <small>{save.name}</small>}
  </button>;
}
