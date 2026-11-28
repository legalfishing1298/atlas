import { Play } from 'lucide-react';
import type { GameFile, LibraryGame, Save, State } from '../api';
import { AddSlot, ConsoleField, GameSlot, NewGameSlot, newGameStatus, status, type Emulators } from '../art';

/** Most recently played first, then most recently added. */
export const byRecency = (saves: Save[], files: Record<string, GameFile>) =>
  [...saves].reverse().sort((a, b) => (files[b.id]?.lastPlayed ?? 0) - (files[a.id]?.lastPlayed ?? 0));

/** The first-run field, shared with the Library. */
export function InsertGame({ busy, addGame, importSave }: { busy: boolean; addGame: () => void; importSave: () => void }) {
  return <ConsoleField label="No games yet">
    <h1>Insert a game</h1>
    <p>Add a game you own to start a new adventure, or import an existing save.</p>
    <div className="console-actions">
      <button className="play" disabled={busy} onClick={addGame}>Add a Game</button>
      <button className="secondary" disabled={busy} onClick={importSave}>Import a Save</button>
    </div>
  </ConsoleField>;
}

export function Home({ state, files, newGames, emulator, play, openGame, openNewGame, addGame, importSave, busy }: {
  state: State; files: Record<string, GameFile>; newGames: LibraryGame[]; emulator: Emulators; play: (save: Save) => void;
  openGame: (id: string) => void; openNewGame: (id: string) => void; addGame: () => void; importSave: () => void; busy: boolean;
}) {
  const games = byRecency(state.saves, files);
  const featured = games[0];
  const fresh = newGames[0];
  if (!featured && !fresh) return <InsertGame busy={busy} addGame={addGame} importSave={importSave} />;
  const file = featured && files[featured.id];
  const ready = !!file?.found && !featured?.session;
  return <>
    {featured ? <ConsoleField game={featured.game} label="Featured">
      <h1>{featured.game}</h1>
      <p>{[featured.name, featured.trainer?.trim() && `Trainer ${featured.trainer.trim()}`].filter(Boolean).join(' · ')}</p>
      <p className="state">{status(featured, file, emulator)}</p>
      <div className="console-actions">
        <button className="play" disabled={busy} onClick={() => (ready ? play(featured) : openGame(featured.id))}>
          {ready ? <><Play size={15} fill="currentColor" /> Play</> : 'Set Up'}
        </button>
        <button className="secondary" onClick={() => openGame(featured.id)}>View Game</button>
      </div>
    </ConsoleField> : <ConsoleField game={fresh!.game ?? fresh!.title} label="Featured">
      <h1>{fresh!.game ?? fresh!.title}</h1>
      <p>{fresh!.console}</p>
      <p className="state">{newGameStatus(fresh!, emulator)}</p>
      <div className="console-actions"><button className="play" onClick={() => openNewGame(fresh!.id)}>View Game</button></div>
    </ConsoleField>}

    <section aria-labelledby="shelf-title">
      <h2 id="shelf-title">Your games</h2>
      <div className="shelf">
        {games.map(g => <GameSlot key={g.id} save={g} saves={games} file={files[g.id]} emulator={emulator} open={openGame} />)}
        {newGames.map(g => <NewGameSlot key={g.id} rom={g} emulators={emulator} open={openNewGame} />)}
        <AddSlot busy={busy} add={addGame} />
      </div>
    </section>
  </>;
}
