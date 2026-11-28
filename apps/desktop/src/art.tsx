import { useEffect, useId, useState } from 'react';
import { loadGameIcon } from './api';

/** Original artwork drawn for Atlas. No official game art or logos. */
const LOOKS: Record<string, [string, string, 'gem' | 'flame' | 'leaf' | 'drop' | 'orb' | 'star']> = {
  Emerald: ['#34d399', '#064e3b', 'gem'], Ruby: ['#f87171', '#7f1d1d', 'gem'], Sapphire: ['#60a5fa', '#1e3a8a', 'gem'],
  FireRed: ['#fb923c', '#991b1b', 'flame'], LeafGreen: ['#a3e635', '#14532d', 'leaf'],
  Red: ['#f87171', '#7f1d1d', 'orb'], Blue: ['#60a5fa', '#1e3a8a', 'drop'], Yellow: ['#fde047', '#a16207', 'star'],
  Gold: ['#fbbf24', '#78350f', 'star'], Silver: ['#cbd5e1', '#334155', 'star'], Crystal: ['#67e8f9', '#155e75', 'gem'],
  Platinum: ['#c4b5fd', '#3b2f73', 'orb'], Diamond: ['#7dd3fc', '#1e3a5f', 'gem'], Pearl: ['#f9a8d4', '#6b2150', 'orb'],
};
// "FireRed / LeafGreen" takes the first name's look.
export const lookFor = (game: string | null | undefined) => LOOKS[game?.split('/')[0]?.trim() ?? ''] ?? (['#818cf8', '#312e81', 'orb'] as const);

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
export function GameIcon({ game }: { game: string | null | undefined }) {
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
    : <DrawnIcon game={game} />;
}

function DrawnIcon({ game }: { game: string | null | undefined }) {
  const id = useId();
  const [light, dark, shape] = lookFor(game);
  return <svg className="game-icon" viewBox="0 0 100 100" aria-hidden="true">
    <defs><linearGradient id={id} x1="0" y1="0" x2="1" y2="1"><stop offset="0" stopColor={light} /><stop offset="1" stopColor={dark} /></linearGradient></defs>
    <rect width="100" height="100" rx="23" fill={`url(#${id})`} />
    <g fill="#ffffff33" stroke="#fff" strokeWidth="3.5" strokeLinejoin="round" strokeLinecap="round">{SHAPES[shape]}</g>
  </svg>;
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
