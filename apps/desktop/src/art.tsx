/**
 * Atlas's own drawings (Poké Ball, scenery, handheld, covers) plus the one place bundled game art is read.
 * Pokémon artwork is only ever the sprite or icon files the app already has; nothing here imitates one.
 */
import { useEffect, useState, type CSSProperties, type ReactNode } from 'react';
import { loadGameIcon } from './api';
import { Sprite } from './components';
import { lookFor } from './games';

// Official artwork of each game's cover Pokémon (art/banners, from PokeAPI's sprites; see docs/ASSET_SOURCES.md).
const BANNERS = import.meta.glob('../../../art/banners/*.png', { eager: true, query: '?url', import: 'default' }) as Record<string, string>;
/** The cover form where it differs from the species' default artwork (PokeAPI Pokémon ids). */
const COVER_FORMS: Record<string, number> = {
  platinum: 10007, black2: 10022, white2: 10023, omegaruby: 10078, alphasapphire: 10077,
  ultrasun: 10155, ultramoon: 10156, sword: 10188, shield: 10189,
};
/** The game's cover Pokémon as official artwork, or undefined when Atlas has none for it. */
export const bannerArt = (game: string | null | undefined) => {
  if (!game) return undefined;
  const id = COVER_FORMS[(game.split('/')[0] ?? '').toLowerCase().replace(/[^a-z0-9]/g, '')] ?? lookFor(game).mascot;
  return id ? BANNERS[`../../../art/banners/${id}.png`] : undefined;
};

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
const SKIES: Record<Daytime, [string, string]> = {
  dawn: ['#f7b7a3', '#fde8c9'], day: ['#63b3ee', '#cdeeff'], dusk: ['#6e5aa8', '#f4a577'], night: ['#121a3d', '#34457a'],
};

/** An original landscape: sky for the time of day, drifting clouds, hills tinted by the game, sea and pixel grass. */
export function Scene({ accent = '#2f9e77', deep = '#0d4a36', time = daytime() }: { accent?: string; deep?: string; time?: Daytime }) {
  const [top, low] = SKIES[time];
  const night = time === 'night';
  const cloud = night ? '#8d9ad0' : '#fff';
  return <div className="scene" aria-hidden="true" style={{ background: `linear-gradient(${top}, ${low} 70%)` }}>
    <svg className="sky" viewBox="0 0 800 300" preserveAspectRatio="xMidYMid slice">
      {night && <g fill="#fff">{[[60, 40], [150, 80], [260, 30], [330, 96], [470, 44], [560, 90], [700, 34], [760, 110], [410, 130]].map(([x, y], i) =>
        <circle key={i} className="star" cx={x} cy={y} r={i % 3 ? 1.4 : 2.2} />)}</g>}
      <circle cx="640" cy={time === 'day' ? 62 : 110} r="30" fill={night ? '#f2f0d8' : '#fff3b8'} opacity=".95" />
      <g className="cloud slow" fill={cloud} opacity={night ? .25 : .85}><path d="M90 96c4-22 36-26 46-8 10-18 44-12 44 8 20-2 24 22 4 22H84c-20 0-16-22 6-22Z" /></g>
      <g className="cloud" fill={cloud} opacity={night ? .18 : .7}><path d="M430 60c3-14 24-17 30-5 7-12 30-8 30 5 14-1 16 15 3 15h-67c-13 0-11-15 4-15Z" /></g>
    </svg>
    <svg className="land" viewBox="0 0 800 180" preserveAspectRatio="xMidYMax slice">
      <path d="M0 120 130 42l70 62 96-84 130 108 90-52 104 56 90-70 90 66v52H0Z" fill={deep} opacity=".45" />
      <path d="M0 132c90-44 190-40 290-8s170 28 270-14 170-30 240-6v76H0Z" fill={accent} opacity=".92" />
      <path d="M0 150c120-26 230 6 330 12s200-34 300-30 130 22 170 18v30H0Z" fill={deep} />
      <g fill="#fff" opacity=".28"><rect className="glint" x="360" y="140" width="34" height="3" /><rect className="glint late" x="430" y="150" width="22" height="3" /><rect className="glint" x="300" y="156" width="18" height="3" /></g>
      <g className="grass" fill={accent}>{[24, 66, 118, 596, 648, 700, 752].map(x =>
        <path key={x} d={`M${x} 180v-14h4v6h4v-12h4v10h4v-8h4v18Z`} />)}</g>
    </svg>
  </div>;
}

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
