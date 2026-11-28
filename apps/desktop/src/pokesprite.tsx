/**
 * PokéSprite icons (art/pokesprite, private use). Names, descriptions and titles come from the same map.json the host
 * reads files through, so text and picture always describe the same identifier. A missing icon falls back to a label
 * or a neutral glyph; it is never replaced by a different ribbon's, form's or variant's art.
 */
import { Award, Circle, Package } from 'lucide-react';
import { useEffect, useState, type ReactNode } from 'react';
import { pokespriteIcon } from './api';
import map from '../../../art/pokesprite/map.json';

type RibbonMeta = { file?: string; name: string; description?: string; title?: string; tiers?: Record<string, { name: string; description?: string }> };
const RIBBONS = map.ribbons as Record<string, RibbonMeta>;
const ORIGINS = map.origins as Record<string, { name: string }>;
/** PKHeX origin marks the pinned PokéSprite revision has no picture for. */
const UNDRAWN: Record<string, string> = { GameBoyAdvance: 'Game Boy Advance Mark', Gen9Paldea: 'Paldea Mark', Gen9ZA: 'Z-A Mark' };

const cache = new Map<string, Promise<string | null>>();
const fetchIcon = (kind: string, key: string) => {
  const id = `${kind}/${key}`;
  if (!cache.has(id)) cache.set(id, Promise.resolve(pokespriteIcon(kind, key)).catch(() => null));
  return cache.get(id)!;
};
export function useIcon(kind: string, key: string | null | undefined) {
  const [source, setSource] = useState<string | null>();
  useEffect(() => {
    let live = true;
    setSource(undefined);
    if (!key) { setSource(null); return; }
    void fetchIcon(kind, key).then(found => { if (live) setSource(found); });
    return () => { live = false; };
  }, [kind, key]);
  return source;
}

/** One pixel icon with its accessible name; `fallback` shows while missing. */
export function Icon({ kind, id, label, className = '', fallback }: { kind: string; id: string | null | undefined; label: string; className?: string; fallback?: ReactNode }) {
  const source = useIcon(kind, id);
  const [smooth, setSmooth] = useState(false);
  // Pixel art (1× files up to 68px) stays sharp; PokéSprite's 2× art for marks and Gen 8 ribbons scales smoothly.
  if (source) return <img className={`ps-icon ${smooth ? 'smooth' : ''} ${className}`} src={source} alt={label} title={label} draggable={false}
    onLoad={e => setSmooth(e.currentTarget.naturalWidth > 68)} />;
  return fallback ? <span className={`ps-icon missing ${className}`} role="img" aria-label={label} title={label}>{fallback}</span> : null;
}

export type Earned = { id: string; count?: number | null; isMark?: boolean };
export const ribbonMeta = (id: string) => RIBBONS[id];
/** Each ribbon a record holds, expanded: a Gen 3 contest count of 3 is the Normal, Super and Hyper ribbons. */
export function expand(list: Earned[]) {
  return list.flatMap(r => {
    const meta = RIBBONS[r.id];
    if (meta?.tiers && r.count) return Array.from({ length: Math.min(r.count, 4) }, (_, i) => ({ key: `${r.id}:${i + 1}`, id: r.id, tier: i + 1, isMark: !!r.isMark }));
    return [{ key: r.id, id: r.id, tier: undefined as number | undefined, isMark: !!r.isMark || r.id.startsWith('RibbonMark') }];
  });
}
export function describe(id: string, tier?: number, fallbackName?: string) {
  const meta = RIBBONS[id];
  const t = tier ? meta?.tiers?.[tier] : undefined;
  return { name: t?.name ?? meta?.name ?? fallbackName ?? id.replace(/^Ribbon(Mark)?/, '').replace(/([a-z])([A-Z0-9])/g, '$1 $2'),
    description: t?.description ?? meta?.description, title: meta?.title };
}

export function RibbonIcon({ id, tier, name, earned = true }: { id: string; tier?: number; name?: string; earned?: boolean }) {
  const info = describe(id, tier, name);
  const label = [info.name, info.title && `Title: ${info.title}`, !earned && 'not earned'].filter(Boolean).join(' · ');
  return <Icon kind="ribbon" id={tier ? `${id}:${tier}` : id} label={label} className={earned ? 'ribbon-art' : 'ribbon-art faded'}
    fallback={<Award size={18} />} />;
}

/** The symbol the games show for where a Pokémon came from. Distinct from marks and ribbons, and from the origin game. */
export function OriginMark({ mark }: { mark: string | null | undefined }) {
  if (!mark) return null;
  const name = ORIGINS[mark]?.name ?? UNDRAWN[mark] ?? mark;
  return <span className="origin-mark"><Icon kind="origin" id={mark} label={name} fallback={<Circle size={14} />} /><span>{name}</span></span>;
}
export const originName = (mark: string | null | undefined) => (mark ? ORIGINS[mark]?.name ?? UNDRAWN[mark] ?? mark : '');

export const BallIcon = ({ id, name }: { id?: number; name?: string }) =>
  id ? <Icon kind="ball" id={String(id)} label={name || 'Poké Ball'} className="ball-art" /> : null;
export const ItemIcon = ({ id, name }: { id?: number; name?: string }) =>
  id ? <Icon kind="item" id={String(id)} label={name || 'Held item'} className="item-art" fallback={<Package size={14} />} /> : null;

/** Earned ribbons and marks in a compact row, with a count of any that did not fit. */
export function RibbonStrip({ earned, limit = 8 }: { earned?: Earned[]; limit?: number }) {
  const all = expand(earned ?? []);
  if (!all.length) return null;
  return <span className="ribbon-strip">{all.slice(0, limit).map(r => <RibbonIcon key={r.key} id={r.id} tier={r.tier} />)}
    {all.length > limit && <small>+{all.length - limit}</small>}</span>;
}
