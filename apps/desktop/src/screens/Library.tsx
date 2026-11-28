import type { GameFile, State } from '../api';
import { AddSlot, GameSlot } from '../art';
import { InsertGame } from './Home';

const count = (n: number, noun: string) => `${n} ${noun}${n === 1 ? '' : 's'}`;

/** Every game, alphabetical, on shelves. */
export function Games({ state, files, emulator, openGame, addSave, busy }: {
  state: State; files: Record<string, GameFile>; emulator: boolean; openGame: (id: string) => void; addSave: () => void; busy: boolean;
}) {
  if (state.saves.length === 0) return <InsertGame busy={busy} addSave={addSave} />;
  const games = [...state.saves].sort((a, b) => (a.game ?? '').localeCompare(b.game ?? '') || a.name.localeCompare(b.name));
  return <>
    <header className="page-head"><h1 className="page-title">Library</h1><span className="muted">{count(new Set(games.map(g => g.game)).size, 'game')}{games.length > new Set(games.map(g => g.game)).size && ` · ${count(games.length, 'save')}`}</span></header>
    <div className="shelf wall">
      {games.map(s => <GameSlot key={s.id} save={s} saves={games} file={files[s.id]} emulator={emulator} open={openGame} />)}
      <AddSlot busy={busy} add={addSave} />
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
