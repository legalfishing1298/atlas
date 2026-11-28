import { ChevronLeft, ChevronRight } from 'lucide-react';
import { createContext, useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { loadSprite, pokespriteIcon } from './api';
import { PokeBall } from './art';
import { TYPE_COLORS } from './games';

/** Bumped when the sprite folder changes, so every sprite reloads. */
export const SpriteVersion = createContext(0);
const cache = new Map<string, Promise<{ source: string; exact: boolean; icon?: boolean } | null>>();
type Look = { species: number; form: number; shiny: boolean; gender: number; speciesName: string };

/**
 * A Pokémon's picture. `box` uses the PokéSprite box icon for the base form; other forms and missing icons use the
 * sprite folder's exact file. Without an exact picture, the name: Atlas never shows another form or variant instead.
 */
export function Sprite({ look, box }: { look: Look; box?: boolean }) {
  const version = useContext(SpriteVersion);
  const [art, setArt] = useState<{ source: string; icon?: boolean }>();
  const { species, form, shiny, gender } = look;
  useEffect(() => {
    let live = true;
    setArt(undefined);
    const icon = box && form === 0;
    const key = [version, species, form, shiny, gender, icon].join(':');
    const folder = () => Promise.resolve(loadSprite({ species, form, shiny, gender })).catch(() => null);
    if (!cache.has(key)) cache.set(key, icon
      ? Promise.resolve(pokespriteIcon('pokemon', `${species}:${shiny ? 1 : 0}:${gender === 1 ? 1 : 0}`)).catch(() => null)
        .then(source => (source ? { source, exact: true, icon: true } : folder()))
      : folder());
    // An inexact match (another form's art) is not shown as this Pokémon.
    void cache.get(key)!.then(found => { if (live && found?.exact) setArt(found); });
    return () => { live = false; };
  }, [version, species, form, shiny, gender, box]);
  return art ? <img className={art.icon ? 'sprite box-icon' : 'sprite'} src={art.source} alt="" draggable={false} /> : <span className="sprite-name">{look.speciesName}</span>;
}

/** The three-point sparkle shiny Pokémon wear. */
export const Shiny = () => <span className="shiny" title="Shiny">✦</span>;

export function Pager({ title, index, count, onChange }: { title: string; index: number; count: number; onChange: (i: number) => void }) {
  return <div className="pager">
    <button className="icon" aria-label={`Previous box before ${title}`} disabled={count < 2} onClick={() => onChange((index + count - 1) % count)}><ChevronLeft size={18} /></button>
    <h2>{title}</h2>
    <button className="icon" aria-label={`Next box after ${title}`} disabled={count < 2} onClick={() => onChange((index + 1) % count)}><ChevronRight size={18} /></button>
  </div>;
}

export function Tabs<T extends string>({ label, tabs, value, onChange }: { label: string; tabs: readonly (readonly [T, string])[]; value: T; onChange: (v: T) => void }) {
  return <div className="tabs" role="tablist" aria-label={label}>{tabs.map(([id, name]) =>
    <button key={id} role="tab" aria-selected={value === id} onClick={() => onChange(id)}>{name}</button>)}</div>;
}

export const Types = ({ types }: { types?: string[] }) => <>{types?.map(t =>
  <span key={t} className="type" style={{ background: TYPE_COLORS[t] ?? '#6f6f6f' }}>{t}</span>)}</>;

/** Nothing here yet: a small picture, one line, and what to do about it. */
export function Empty({ art, title, children }: { art: ReactNode; title: string; children?: ReactNode }) {
  return <div className="empty"><div className="empty-art" aria-hidden="true">{art}</div><h2>{title}</h2>{children}</div>;
}

export function Loading({ label }: { label: string }) {
  return <p className="loading" role="status"><PokeBall size={28} mood="rock" /> {label}</p>;
}

export function Dialog({ title, children, confirm, busy, disabled, onConfirm, onClose }: {
  title: string; children: ReactNode; confirm: string; busy: boolean; disabled?: boolean; onConfirm: () => void; onClose: () => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => { const d = ref.current; d?.showModal(); return () => d?.close(); }, []);
  return <dialog ref={ref} aria-label={title} onCancel={e => { e.preventDefault(); if (!busy) onClose(); }}>
    <h2>{title}</h2>
    {children}
    <div className="actions end">
      {busy && <PokeBall size={22} mood="rock" />}
      <button data-gamepad-back disabled={busy} onClick={onClose}>Cancel</button>
      <button className="primary" disabled={busy || disabled} onClick={onConfirm}>{busy ? 'Working…' : confirm}</button>
    </div>
  </dialog>;
}
