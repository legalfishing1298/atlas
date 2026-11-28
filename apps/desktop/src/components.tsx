import { createContext, useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { loadSprite } from './api';

/** Bumped when the sprite folder changes, so every sprite reloads. */
export const SpriteVersion = createContext(0);
const cache = new Map<string, Promise<{ source: string; exact: boolean } | null>>();
type Look = { species: number; form: number; shiny: boolean; gender: number; speciesName: string };

/** A sprite from the user's own folder. Without one, the name: Atlas never substitutes art. */
export function Sprite({ look }: { look: Look }) {
  const version = useContext(SpriteVersion);
  const [art, setArt] = useState<string>();
  const { species, form, shiny, gender } = look;
  useEffect(() => {
    let live = true;
    setArt(undefined);
    const key = [version, species, form, shiny, gender].join(':');
    if (!cache.has(key)) cache.set(key, Promise.resolve(loadSprite({ species, form, shiny, gender })).catch(() => null));
    // An inexact match (another form's art) is not shown as this Pokémon.
    void cache.get(key)!.then(found => { if (live && found?.exact) setArt(found.source); });
    return () => { live = false; };
  }, [version, species, form, shiny, gender]);
  return art ? <img className="sprite" src={art} alt="" draggable={false} /> : <span className="sprite-name">{look.speciesName}</span>;
}

export function Pager({ title, index, count, onChange }: { title: string; index: number; count: number; onChange: (i: number) => void }) {
  return <div className="pager">
    <button className="quiet" aria-label={`Previous box before ${title}`} disabled={count < 2} onClick={() => onChange((index + count - 1) % count)}>‹</button>
    <h2>{title}</h2>
    <button className="quiet" aria-label={`Next box after ${title}`} disabled={count < 2} onClick={() => onChange((index + 1) % count)}>›</button>
  </div>;
}

export function Dialog({ title, children, confirm, busy, disabled, onConfirm, onClose }: {
  title: string; children: ReactNode; confirm: string; busy: boolean; disabled?: boolean; onConfirm: () => void; onClose: () => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => { const d = ref.current; d?.showModal(); return () => d?.close(); }, []);
  return <dialog ref={ref} aria-label={title} onCancel={e => { e.preventDefault(); if (!busy) onClose(); }}>
    <h2>{title}</h2>
    {children}
    <div className="actions">
      <button data-gamepad-back disabled={busy} onClick={onClose}>Cancel</button>
      <button className="primary" disabled={busy || disabled} onClick={onConfirm}>{busy ? 'Working…' : confirm}</button>
    </div>
  </dialog>;
}
