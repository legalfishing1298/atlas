import { ChevronLeft, ChevronRight, Play, Plus } from 'lucide-react';
import { useState } from 'react';
import type { GameFile, Save, State } from '../api';
import { Backdrop, GameIcon } from '../art';

/** Most recently played first, then most recently added. */
export const byRecency = (saves: Save[], files: Record<string, GameFile>) =>
  [...saves].reverse().sort((a, b) => (files[b.id]?.lastPlayed ?? 0) - (files[a.id]?.lastPlayed ?? 0));

export function Home({ state, files, play, openGame, addSave, busy }: {
  state: State; files: Record<string, GameFile>; play: (save: Save) => void; openGame: (id: string) => void;
  addSave: () => void; busy: boolean;
}) {
  const games = byRecency(state.saves, files);
  const [index, setIndex] = useState(0);
  const featured = games[Math.min(index, games.length - 1)];
  const file = featured && files[featured.id];
  const ready = !!file?.found && !featured?.session;
  const step = (by: number) => setIndex((Math.min(index, games.length - 1) + by + games.length) % games.length);

  return <>
    <section className="hero" aria-label="Featured">
      <Backdrop game={featured?.game} />
      <div className="hero-text">
        {featured ? <>
          <p className="eyebrow">{featured.session ? 'Needs attention' : file?.lastPlayed ? 'Continue Playing' : file?.found ? 'Ready to Play' : 'Set Up'}</p>
          <h1>{featured.game}</h1>
          <p>{featured.name}</p>
          <div className="hero-actions">
            <button className="pill" disabled={busy} onClick={() => (ready ? play(featured) : openGame(featured.id))}>
              {ready ? <><Play size={16} fill="currentColor" /> Play</> : 'Set Up'}
            </button>
            <button className="glass" onClick={() => openGame(featured.id)}>View Game</button>
          </div>
        </> : <>
          <img src="/atlas-logo.png" alt="" />
          <h1>Atlas</h1>
          <p>Play. Collect. Transfer. Anywhere.</p>
          <div className="hero-actions"><button className="pill" disabled={busy} onClick={addSave}>Add a Save</button></div>
        </>}
      </div>
      {games.length > 1 && <>
        <button className="hero-arrow left" aria-label="Previous game" onClick={() => step(-1)}><ChevronLeft /></button>
        <button className="hero-arrow right" aria-label="Next game" onClick={() => step(1)}><ChevronRight /></button>
        <div className="dots" aria-hidden="true">{games.map((g, i) => <span key={g.id} className={g.id === featured?.id ? 'on' : ''} data-i={i} />)}</div>
      </>}
    </section>

    <section aria-labelledby="games-title">
      <h2 id="games-title">{games.some(g => files[g.id]?.lastPlayed) ? 'Continue Playing' : 'Your Games'}</h2>
      <div className="icon-row">
        {games.map(g => <button key={g.id} className="app" onClick={() => openGame(g.id)} aria-label={`${g.game}, ${g.name}`}>
          <GameIcon game={g.game} /><span>{g.game}</span><small>{g.name}</small>
        </button>)}
        <button className="app add" disabled={busy} onClick={addSave} aria-label="Add a game"><span className="game-icon"><Plus size={30} /></span><span>Add Game</span></button>
      </div>
    </section>
  </>;
}
