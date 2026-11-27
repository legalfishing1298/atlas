import { Plus } from 'lucide-react';
import type { State } from '../api';

export function Games({ state, openSave, addSave, busy }: { state: State; openSave: (id: string) => void; addSave: () => void; busy: boolean }) {
  return <>
    <div className="toolbar end"><button disabled={busy} onClick={addSave}><Plus size={15} /> Add save…</button></div>
    {state.saves.length === 0 && <p className="empty muted">No saves yet. Atlas keeps its own copy and never changes your original file.</p>}
    <div className="cards">{state.saves.map(s =>
      <button key={s.id} className="game-card" data-game={s.game ?? ''} onClick={() => openSave(s.id)}>
        <strong>{s.game}</strong><small>{[s.name, s.trainer?.trim()].filter(Boolean).join(' · ')}</small>
      </button>)}</div>
    {state.saves.length > 0 && <p className="muted center">Choose a game to open its boxes. Playing inside Atlas isn’t available yet.</p>}
  </>;
}

export function ActivityLog({ state }: { state: State }) {
  const label = { committed: '', prepared: ' · unfinished', aborted: ' · not completed', conflict: ' · needs attention' };
  if (state.operations.length === 0) return <p className="empty muted">Transfers you make will appear here.</p>;
  return <ul className="list">{state.operations.map(o => <li key={o.id}>
    <span>{o.kind === 'update' ? `${o.saveName ?? 'A save'} updated from a file` : `${o.speciesName} ${o.kind === 'deposit' ? 'moved to the Bank from' : 'moved into'} ${o.saveName ?? 'a save'}`}{label[o.status]}</span>
    <time dateTime={o.at}>{new Date(o.at).toLocaleString()}</time>
  </li>)}</ul>;
}
