import { Plus } from 'lucide-react';
import type { State } from '../api';
import { GameIcon } from '../art';

export function Games({ state, openGame, addSave, busy }: { state: State; openGame: (id: string) => void; addSave: () => void; busy: boolean }) {
  return <>
    <h1 className="page-title">Library</h1>
    {state.saves.length === 0 && <p className="muted">No games yet. Add a save file: Atlas keeps its own copy and never changes your original.</p>}
    <div className="icon-grid">
      {state.saves.map(s => <button key={s.id} className="app" onClick={() => openGame(s.id)} aria-label={`${s.game}, ${s.name}`}>
        <GameIcon game={s.game} /><span>{s.game}</span><small>{s.name}</small>
      </button>)}
      <button className="app add" disabled={busy} onClick={addSave} aria-label="Add a game"><span className="game-icon"><Plus size={30} /></span><span>Add Game</span></button>
    </div>
  </>;
}

export function ActivityLog({ state }: { state: State }) {
  const label = { committed: '', prepared: ' · unfinished', aborted: ' · not completed', conflict: ' · needs attention' };
  return <>
    <h1 className="page-title">Activity</h1>
    {state.operations.length === 0 ? <p className="muted">Transfers and saved play sessions will appear here.</p>
      : <ul className="list">{state.operations.map(o => <li key={o.id}>
        <span>{o.kind === 'update' ? `${o.saveName ?? 'A save'} was updated` : `${o.speciesName} ${o.kind === 'deposit' ? 'moved to the Bank from' : 'moved into'} ${o.saveName ?? 'a save'}`}{label[o.status]}</span>
        <time dateTime={o.at}>{new Date(o.at).toLocaleString()}</time>
      </li>)}</ul>}
  </>;
}
