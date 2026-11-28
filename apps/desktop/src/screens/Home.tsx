import { Play, Plus } from 'lucide-react';
import type { CSSProperties } from 'react';
import type { GameFile, Save, State } from '../api';
import { Cartridge, emulatorFor, lookFor } from '../art';

/** Most recently played first, then most recently added. */
export const byRecency = (saves: Save[], files: Record<string, GameFile>) =>
  [...saves].reverse().sort((a, b) => (files[b.id]?.lastPlayed ?? 0) - (files[a.id]?.lastPlayed ?? 0));

const relative = new Intl.RelativeTimeFormat(undefined, { numeric: 'auto' });
/** "2 hours ago", "yesterday", "3 weeks ago". */
export function playedAgo(at: number, now = Date.now()) {
  const minutes = Math.round((at - now) / 60000);
  for (const [unit, size] of [['week', 10080], ['day', 1440], ['hour', 60]] as const)
    if (Math.abs(minutes) >= size) return relative.format(Math.round(minutes / size), unit);
  return Math.abs(minutes) < 1 ? 'just now' : relative.format(minutes, 'minute');
}

/** One short line of state under a game: only what the player needs to know. */
function status(save: Save, file: GameFile | undefined, emulator: boolean) {
  if (save.session) return 'Session still open';
  const runs = emulatorFor(save.game, emulator);
  if (runs !== 'mGBA') return runs;
  if (!file?.found) return file?.file ? 'Game file missing' : 'Needs your game file';
  return file.lastPlayed ? `Played ${playedAgo(file.lastPlayed)}` : 'Ready to play';
}

export function Home({ state, files, emulator, play, openGame, addSave, busy }: {
  state: State; files: Record<string, GameFile>; emulator: boolean; play: (save: Save) => void; openGame: (id: string) => void;
  addSave: () => void; busy: boolean;
}) {
  const games = byRecency(state.saves, files);
  const featured = games[0];
  if (!featured) return <section className="console vacant" aria-label="No games yet">
    <Cartridge blank />
    <div className="console-text">
      <h1>Insert a game</h1>
      <p>Add a save from a game you own. Atlas keeps its own copy.</p>
      <div className="console-actions"><button className="play" disabled={busy} onClick={addSave}>Add a Save</button></div>
    </div>
  </section>;

  const file = files[featured.id];
  const ready = !!file?.found && !featured.session;
  const [light, dark] = lookFor(featured.game);
  return <>
    <section className="console" aria-label="Featured" style={{ '--l': light, '--d': dark } as CSSProperties}>
      <Cartridge key={featured.id} game={featured.game} />
      <div className="console-text">
        <h1>{featured.game}</h1>
        <p>{[featured.name, featured.trainer?.trim() && `Trainer ${featured.trainer.trim()}`].filter(Boolean).join(' · ')}</p>
        <p className="state">{status(featured, file, emulator)}</p>
        <div className="console-actions">
          <button className="play" disabled={busy} onClick={() => (ready ? play(featured) : openGame(featured.id))}>
            {ready ? <><Play size={15} fill="currentColor" /> Play</> : 'Set Up'}
          </button>
          <button className="secondary" onClick={() => openGame(featured.id)}>View Game</button>
        </div>
      </div>
    </section>

    <section aria-labelledby="shelf-title">
      <h2 id="shelf-title">Your games</h2>
      <div className="shelf">
        {games.map(g => {
          const twin = games.filter(s => s.game === g.game).length > 1;
          const line = status(g, files[g.id], emulator);
          return <button key={g.id} className="slot" onClick={() => openGame(g.id)} aria-label={`${g.game}, ${g.name}, ${line}`}>
            <Cartridge game={g.game} />
            <span className="ledge" />
            <span className="title">{g.game}{twin && <small> · {g.name}</small>}</span>
            <small>{line}</small>
          </button>;
        })}
        <button className="slot add" disabled={busy} onClick={addSave} aria-label="Add a game">
          <span className="cart blank"><span className="ridges" /><span className="label"><Plus size={26} /></span></span>
          <span className="ledge" />
          <span className="title">Add Game</span>
        </button>
      </div>
    </section>
  </>;
}
