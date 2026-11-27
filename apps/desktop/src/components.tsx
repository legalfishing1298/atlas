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

/** Original vector artwork drawn for Atlas. */
export function Landscape() {
  return <svg className="landscape" viewBox="0 0 800 360" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
    <defs>
      <linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#8cc8ff" /><stop offset="1" stopColor="#e8f5ff" /></linearGradient>
      <linearGradient id="peak" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#6f8fd6" /><stop offset="1" stopColor="#a9c4ee" /></linearGradient>
      <linearGradient id="water" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#79c7ee" /><stop offset="1" stopColor="#3f9fd8" /></linearGradient>
    </defs>
    <rect width="800" height="360" fill="url(#sky)" />
    <g fill="#fff" opacity=".85"><ellipse cx="170" cy="70" rx="62" ry="17" /><ellipse cx="205" cy="58" rx="38" ry="22" /><ellipse cx="660" cy="52" rx="74" ry="15" /><ellipse cx="630" cy="42" rx="34" ry="19" /></g>
    <path d="M250 252 470 62 505 90 530 78 760 252Z" fill="url(#peak)" />
    <path d="M470 62 418 107l24-6 14 20 22-20 26 16 12-18 14 5-25-26-25 12Z" fill="#fff" />
    <path d="M0 232C90 190 170 215 250 232S400 190 500 226 690 200 800 214V360H0Z" fill="#7fc2a0" />
    <path d="M0 262c120-26 240 8 360-6s300-36 440-4v108H0Z" fill="url(#water)" />
    <path d="M0 300c70-44 150-40 240 0s120 40 170 60H0Z" fill="#4da66d" />
    <path d="M520 360c40-52 130-84 280-72v72Z" fill="#5db377" />
    <g fill="#2f7f55">{[34, 62, 88, 128, 690, 722, 756, 780].map((x, i) => <path key={x} d={`M${x} ${282 + (i % 3) * 9}l14 34h-28Z`} />)}</g>
    <g><path d="M620 292h40v26h-40Z" fill="#fff" /><path d="M613 294l27-22 27 22Z" fill="#e8645a" /></g>
  </svg>;
}
