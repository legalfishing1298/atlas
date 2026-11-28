import type { GameFile, LibraryGame, State } from '../api';
import { AddSlot, GameSlot, NewGameSlot, type Emulators } from '../art';
import { InsertGame } from './Home';

const count = (n: number, noun: string) => `${n} ${noun}${n === 1 ? '' : 's'}`;

/** Every game, alphabetical, on shelves: playthroughs and game files not started yet. */
export function Games({ state, files, newGames, emulator, openGame, openNewGame, addGame, importSave, busy }: {
  state: State; files: Record<string, GameFile>; newGames: LibraryGame[]; emulator: Emulators;
  openGame: (id: string) => void; openNewGame: (id: string) => void; addGame: () => void; importSave: () => void; busy: boolean;
}) {
  if (state.saves.length === 0 && newGames.length === 0) return <InsertGame busy={busy} addGame={addGame} importSave={importSave} />;
  const games = [...state.saves].sort((a, b) => (a.game ?? '').localeCompare(b.game ?? '') || a.name.localeCompare(b.name));
  const fresh = [...newGames].sort((a, b) => (a.game ?? a.title).localeCompare(b.game ?? b.title));
  const titles = new Set([...games.map(g => g.game), ...fresh.map(g => g.game ?? g.title)]).size;
  return <>
    <header className="page-head">
      <h1 className="page-title">Library</h1>
      <span className="muted">{count(titles, 'game')}{games.length > 0 && ` · ${count(games.length, 'save')}`}</span>
      <button className="quiet" disabled={busy} onClick={importSave}>Import a Save…</button>
    </header>
    <div className="shelf wall">
      {games.map(s => <GameSlot key={s.id} save={s} saves={games} file={files[s.id]} emulator={emulator} open={openGame} />)}
      {fresh.map(g => <NewGameSlot key={g.id} rom={g} emulators={emulator} open={openNewGame} />)}
      <AddSlot busy={busy} add={addGame} />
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
