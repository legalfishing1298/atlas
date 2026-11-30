import { ArrowLeftRight, BookOpen, CloudOff, Gamepad2, Gift, History, House, Settings } from 'lucide-react';
import { useEffect, useState, type ReactNode } from 'react';
import { PokeBall } from '../art';

export type Section = 'home' | 'games' | 'pokemon' | 'transfer' | 'livingdex' | 'events' | 'activity' | 'settings';
/** Dock order; L1 and R1 on a controller step through it. */
export const SECTIONS: readonly (readonly [Section, string, ReactNode, string?])[] = [
  ['home', 'Home', <House key="i" />], ['games', 'Games', <Gamepad2 key="i" />], ['pokemon', 'Pokémon', <PokeBall key="i" size={22} />],
  ['transfer', 'Transfer', <ArrowLeftRight key="i" />], ['livingdex', 'LivingDex', <BookOpen key="i" />],
  ['events', 'Events', <Gift key="i" />], ['activity', 'Activity', <History key="i" />], ['settings', 'Settings', <Settings key="i" />],
];

/** A little sparkle wherever the pointer taps, like a stylus on a touch screen. Purely decorative. */
function TapSparkles() {
  useEffect(() => {
    const tap = (e: PointerEvent) => {
      if (e.button !== 0) return;
      const spark = document.createElement('span');
      spark.className = 'tap';
      spark.setAttribute('aria-hidden', 'true');
      spark.style.left = `${e.clientX}px`; spark.style.top = `${e.clientY}px`;
      document.body.append(spark);
      setTimeout(() => spark.remove(), 520);
    };
    window.addEventListener('pointerdown', tap);
    return () => window.removeEventListener('pointerdown', tap);
  }, []);
  return null;
}

const step = (by: number) => window.dispatchEvent(new CustomEvent('atlas:tab', { detail: by }));

function Clock() {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => { const t = setInterval(() => setNow(new Date()), 15_000); return () => clearInterval(t); }, []);
  return <time className="clock" dateTime={now.toISOString()}>
    <span className="date">{now.toLocaleDateString([], { month: 'numeric', day: 'numeric' })}</span>
    {now.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' })}
  </time>;
}

/** The console shell: a status bar along the top and a dock of section bubbles along the bottom. */
export function Sidebar({ current, go }: { current: Section | undefined; go: (s: Section) => void }) {
  const [cloud, setCloud] = useState(false);
  const title = SECTIONS.find(([id]) => id === current)?.[1];
  return <>
    <TapSparkles />
    <header className="statusbar">
      <button className="brand" aria-label="Atlas home" onClick={() => go('home')}><img src="/atlas-logo.png" alt="" /><span>Atlas</span></button>
      {title && current !== 'home' && <span className="where" aria-hidden="true">{title}</span>}
      <span className="spacer" />
      <div className="sync">
        <button aria-label="Sync status" aria-expanded={cloud} onClick={() => setCloud(!cloud)}><CloudOff size={16} /><span className="label">This device only</span></button>
        {cloud && <p className="popover" role="status">Saved on this device only. Google Drive sync isn’t available yet.</p>}
      </div>
      <Clock />
    </header>
    <nav className="dock" aria-label="Sections">
      <button className="shoulder l" aria-label="L, previous section" title="Previous section (L)" onClick={() => step(-1)}>L</button>
      {SECTIONS.map(([id, label, icon, note]) =>
      <button key={id} className={`nav-${id}`} title={note ? `${label} (${note.toLowerCase()})` : label} aria-label={label}
        aria-current={current === id ? 'page' : undefined} onClick={() => go(id)}>
        <span className="bubble">{icon}</span><span className="label">{label}</span>
      </button>)}
      <button className="shoulder r" aria-label="R, following section" title="Following section (R)" onClick={() => step(1)}>R</button>
    </nav>
  </>;
}
