/**
 * Atlas's own drawings (Poké Ball, handheld, covers) and game icons. Banners are mapped in gameArt.ts.
 * Pokémon artwork is only ever the sprite or icon files the app already has; nothing here imitates one.
 */
import { useEffect, useState, type CSSProperties, type ReactNode } from 'react';
import { loadGameIcon } from './api';
import { Sprite } from './components';
import { lookFor } from './games';

/** rock: working · catch: a confirmed success clicking shut · idle: still */
export function PokeBall({ size = 24, mood = 'idle' }: { size?: number; mood?: 'idle' | 'rock' | 'catch' }) {
  return <span className={`ball ${mood}`} style={{ width: size, height: size }} aria-hidden="true">
    <svg viewBox="0 0 32 32" width={size} height={size}>
      <circle cx="16" cy="16" r="14" fill="#fff" />
      <path d="M2 16a14 14 0 0 1 28 0Z" fill="#e0354b" />
      <path d="M2 16h28" stroke="#2a2630" strokeWidth="2.6" />
      <circle cx="16" cy="16" r="14" fill="none" stroke="#2a2630" strokeWidth="2.2" />
      <circle cx="16" cy="16" r="4.6" fill="#fff" stroke="#2a2630" strokeWidth="2.4" />
      <path d="M7 11a10 10 0 0 1 6-6" stroke="#fff9" strokeWidth="2" fill="none" strokeLinecap="round" />
    </svg>
    {mood === 'catch' && <span className="burst"><i /><i /><i /><i /><i /><i /></span>}
  </span>;
}

export type Daytime = 'dawn' | 'day' | 'dusk' | 'night';
export const daytime = (hour = new Date().getHours()): Daytime =>
  hour < 5 || hour >= 20 ? 'night' : hour < 9 ? 'dawn' : hour < 17 ? 'day' : 'dusk';
/** The game's cover Pokémon, drawn from the sprite files. Without them, nothing. */
export function Mascot({ species, className = 'mascot' }: { species: number; className?: string }) {
  if (!species) return null;
  return <span className={className} aria-hidden="true">
    <Sprite look={{ species, form: 0, shiny: false, gender: 0, speciesName: '' }} />
  </span>;
}

const icons = new Map<string, Promise<string | null>>();
/** The game's own art (the icon set in art/game-icons) as a data URI; null when Atlas has none, undefined while loading. */
export function useGameArt(game: string | null | undefined) {
  const [source, setSource] = useState<string | null>();
  useEffect(() => {
    let live = true;
    setSource(undefined);
    if (!game) { setSource(null); return; }
    if (!icons.has(game)) icons.set(game, Promise.resolve(loadGameIcon(game)).catch(() => null));
    void icons.get(game)!.then(found => { if (live) setSource(found ?? null); });
    return () => { live = false; };
  }, [game]);
  return source;
}

/** The game's own art if Atlas has it, else the fallback the caller supplies. */
export function GameIcon({ game, fallback }: { game: string | null | undefined; fallback: ReactNode }) {
  const source = useGameArt(game);
  const [pixel, setPixel] = useState(false);
  return source
    ? <img className={pixel ? 'game-icon pixel' : 'game-icon'} src={source} alt="" draggable={false} onLoad={e => setPixel(e.currentTarget.naturalWidth <= 64)} />
    : <>{fallback}</>;
}

export const gameVars = (game: string | null | undefined) => {
  const look = lookFor(game);
  return { '--game': look.accent, '--game-deep': look.deep } as CSSProperties;
};

/** A cover: the game's icon, or a composed one from its colour, its cover Pokémon and its name. */
export function Cover({ game, small }: { game: string | null | undefined; small?: boolean }) {
  const look = lookFor(game);
  return <span className={small ? 'cover small' : 'cover'} style={gameVars(game)} aria-hidden="true">
    <GameIcon game={game} fallback={<span className="composed">
      <svg viewBox="0 0 100 40" preserveAspectRatio="none"><path d="M0 22C20 4 38 8 55 20s30 8 45-6v26H0Z" /></svg>
      <Mascot species={look.mascot} />
      {!small && <span className="lettering">{game}</span>}
    </span>} />
  </span>;
}

/** An original handheld, used while a game is being added and where there are none yet. */
export function Handheld({ size = 96, busy }: { size?: number; busy?: boolean }) {
  return <svg className={busy ? 'handheld busy' : 'handheld'} width={size} height={size * .64} viewBox="0 0 100 64" aria-hidden="true">
    <rect x="1" y="1" width="98" height="62" rx="16" className="shell" />
    <rect x="29" y="9" width="42" height="34" rx="4" className="screen" />
    <path d="M29 36c10-9 18-6 24-1s12 2 18-4v8a4 4 0 0 1-4 4H33a4 4 0 0 1-4-4Z" className="hill" />
    <path d="M13 24h5v-5h6v5h5v6h-5v5h-6v-5h-5Z" className="keys" />
    <circle cx="80" cy="31" r="4.5" className="keys" /><circle cx="89" cy="22" r="4.5" className="keys" />
    <rect x="39" y="50" width="9" height="4" rx="2" className="keys" /><rect x="52" y="50" width="9" height="4" rx="2" className="keys" />
  </svg>;
}
