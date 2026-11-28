import { ArrowLeftRight, BookOpen, CloudOff, Gamepad2, Gift, History, House, Settings } from 'lucide-react';
import { useState, type ReactNode } from 'react';
import { PokeBall } from '../art';

export type Section = 'home' | 'games' | 'pokemon' | 'transfer' | 'livingdex' | 'events' | 'activity' | 'settings';
/** Sidebar order; L1 and R1 on a controller step through it. */
export const SECTIONS: readonly (readonly [Section, string, ReactNode, string?])[] = [
  ['home', 'Home', <House key="i" />], ['games', 'Games', <Gamepad2 key="i" />], ['pokemon', 'Pokémon', <PokeBall key="i" size={19} />],
  ['transfer', 'Transfer', <ArrowLeftRight key="i" />], ['livingdex', 'LivingDex', <BookOpen key="i" />, 'Planned'],
  ['events', 'Events', <Gift key="i" />, 'Planned'], ['activity', 'Activity', <History key="i" />], ['settings', 'Settings', <Settings key="i" />],
];

export function Sidebar({ current, go }: { current: Section | undefined; go: (s: Section) => void }) {
  const [cloud, setCloud] = useState(false);
  return <header className="side">
    <button className="brand" aria-label="Atlas home" onClick={() => go('home')}><img src="/atlas-logo.png" alt="" /><span>Atlas</span></button>
    <nav aria-label="Sections">{SECTIONS.map(([id, label, icon, note]) =>
      <button key={id} className={`nav-${id}`} title={note ? `${label} (${note.toLowerCase()})` : label} aria-label={label}
        aria-current={current === id ? 'page' : undefined} onClick={() => go(id)}>
        {icon}<span className="label">{label}</span>{note && <small>{note}</small>}
      </button>)}</nav>
    <div className="sync">
      <button aria-label="Sync status" aria-expanded={cloud} onClick={() => setCloud(!cloud)}><CloudOff size={17} /><span className="label">This device only</span></button>
      {cloud && <p className="popover" role="status">Saved on this device only. Google Drive sync isn’t available yet.</p>}
    </div>
  </header>;
}
