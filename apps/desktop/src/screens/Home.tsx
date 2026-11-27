import { ArrowLeftRight, Activity, Box, ChevronRight, CloudOff, Settings } from 'lucide-react';
import { useState } from 'react';
import type { State } from '../api';
import { Landscape } from '../components';
import type { Screen } from '../App';

export function Home({ state, go, openSave, addSave, busy }: {
  state?: State; go: (screen: Screen) => void; openSave: (id: string) => void; addSave: () => void; busy: boolean;
}) {
  const [cloud, setCloud] = useState(false);
  const saves = state?.saves ?? [];
  const last = state?.operations[0];
  const stored = state?.bank.entries.length ?? 0;
  const shortcuts = [
    { to: 'collection' as const, icon: Box, label: 'My Collection', note: `${stored} Pokémon stored` },
    { to: 'transfer' as const, icon: ArrowLeftRight, label: 'Transfer', note: 'Move Pokémon between saves' },
    { to: 'activity' as const, icon: Activity, label: 'Activity', note: last ? `${last.kind === 'update' ? 'A save was updated' : `${last.speciesName} ${last.kind === 'deposit' ? 'moved to the Bank' : 'moved into a save'}`}${last.status === 'committed' ? '' : ' (not completed)'}` : 'Nothing yet' },
  ];
  return <div className="home">
    <nav className="home-tools" aria-label="Status and settings">
      <button className="icon" aria-label="Sync status" aria-expanded={cloud} onClick={() => setCloud(!cloud)}><CloudOff size={17} /></button>
      <button className="icon" aria-label="Settings" onClick={() => go('settings')}><Settings size={17} /></button>
      {cloud && <p className="popover" role="status">Saved on this device only. Google Drive sync isn’t available yet.</p>}
    </nav>
    <section className="hero">
      <Landscape />
      <div className="brand">
        <img src="/atlas-logo.png" alt="" />
        <h1>Atlas</h1>
        <p>Play. Collect. Transfer. Anywhere.</p>
        <button className="pill" disabled={busy || !state} onClick={() => (saves.length ? go('games') : addSave())}>{saves.length ? 'Open Games' : 'Add a Save'}</button>
      </div>
    </section>

    <section aria-labelledby="games-title">
      <h2 id="games-title">{saves.length ? 'Your Games' : 'Get started'}</h2>
      {saves.length === 0
        ? <p className="muted">Add a save file to see your Pokémon. Atlas works on its own copy and never changes your original.</p>
        : <div className="cards">{saves.slice(-3).reverse().map(s =>
          <button key={s.id} className="game-card" data-game={s.game ?? ''} onClick={() => openSave(s.id)}>
            <strong>{s.game}</strong><small>{s.name}</small>
          </button>)}</div>}
    </section>

    <section className="shortcuts" aria-label="Sections">
      {shortcuts.map(({ to, icon: Icon, label, note }) =>
        <button key={to} aria-label={label} onClick={() => go(to)}>
          <span className="tile"><Icon size={18} /></span>
          <span className="label"><strong>{label}</strong><small>{note}</small></span>
          <ChevronRight size={16} />
        </button>)}
    </section>
  </div>;
}
