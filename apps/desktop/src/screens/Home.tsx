import { ArrowLeftRight, ChevronRight, Play, Plus } from 'lucide-react';
import { useState, type ReactNode } from 'react';
import type { BankEntry, GameFile, LibraryGame, Save, State } from '../api';
import { Cover, daytime, gameVars, Handheld, Mascot, PokeBall, Scene } from '../art';
import { Empty, Shiny, Sprite } from '../components';
import { CONSOLE_NAMES, consoleOf, lookFor, newGameStatus, status, type Emulators } from '../games';

/** Most recently played first, then most recently added. */
export const byRecency = (saves: Save[], files: Record<string, GameFile>) =>
  [...saves].reverse().sort((a, b) => (files[b.id]?.lastPlayed ?? 0) - (files[a.id]?.lastPlayed ?? 0));

const GREETINGS = { dawn: 'Good morning', day: 'Good afternoon', dusk: 'Good evening', night: 'Up late' };

/** First run, shared with the library. */
export function InsertGame({ busy, addGame, importSave }: { busy: boolean; addGame: () => void; importSave: () => void }) {
  return <Empty art={<Handheld size={190} />} title="Your adventure starts here">
    <p>Add a game you own to begin, or bring an existing save with you.</p>
    <div className="actions">
      <button className="primary big" disabled={busy} onClick={addGame}><Plus size={17} /> Add a Game</button>
      <button className="big" disabled={busy} onClick={importSave}>Import a Save</button>
    </div>
  </Empty>;
}

/** A game's scene: sky, hills in its colour, its cover Pokémon, and whatever the caller puts on top. */
export function Hero({ game, label, children }: { game: string | null | undefined; label: string; children: ReactNode }) {
  const look = lookFor(game);
  return <section className="hero" aria-label={label} style={gameVars(game)}>
    <Scene accent={look.accent} deep={look.deep} />
    <Mascot key={look.mascot} species={look.mascot} />
    <div className="hero-text">{children}</div>
  </section>;
}

export function GameTile({ save, saves, file, emulator, open }: {
  save: Save; saves: Save[]; file?: GameFile; emulator: Emulators; open: (id: string) => void;
}) {
  const twin = saves.filter(s => s.game === save.game).length > 1;
  const line = status(save, file, emulator);
  return <button className="tile-game" onClick={() => open(save.id)} aria-label={`${save.game}, ${save.name}, ${line}`}>
    <Cover game={save.game} />
    <span className="name">{save.game}{twin && <em> · {save.name}</em>}</span>
    <small>{CONSOLE_NAMES[consoleOf(save.game)]}</small>
    <small>{line}</small>
  </button>;
}

export function RomTile({ rom, emulator, open }: { rom: LibraryGame; emulator: Emulators; open: (id: string) => void }) {
  const line = newGameStatus(rom, emulator);
  const name = rom.game ?? rom.title;
  return <button className="tile-game" onClick={() => open(rom.id)} aria-label={`${name}, new game, ${line}`}>
    <Cover game={name} />
    <span className="name">{name}</span>
    <small>{rom.console}</small>
    <small>{line}</small>
  </button>;
}

export function Home({ state, files, newGames, emulator, play, openGame, openNewGame, addGame, importSave, busy, openGames, openTransfer, openPokemon }: {
  state: State; files: Record<string, GameFile>; newGames: LibraryGame[]; emulator: Emulators; play: (save: Save) => void;
  openGame: (id: string) => void; openNewGame: (id: string) => void; addGame: () => void; importSave: () => void; busy: boolean;
  openGames: () => void; openTransfer: () => void; openPokemon: () => void;
}) {
  const games = byRecency(state.saves, files);
  const [pick, setPick] = useState<string>();
  const featured = games.find(g => g.id === pick) ?? games[0];
  const fresh = newGames[0];
  if (!featured && !fresh) return <InsertGame busy={busy} addGame={addGame} importSave={importSave} />;
  const file = featured && files[featured.id];
  const ready = !!file?.found && !featured?.session;
  const trainer = featured?.trainer?.trim();
  const arrivals: BankEntry[] = [...state.bank.entries].sort((a, b) => b.addedUtc?.localeCompare(a.addedUtc ?? '') ?? 0).slice(0, 8);
  return <>
    <h1 className="greeting">{GREETINGS[daytime()]}, {trainer || 'Trainer'}</h1>
    {featured ? <Hero game={featured.game} label="Featured">
      <h2>{featured.game}</h2>
      <p>{featured.name} · {status(featured, file, emulator)}</p>
      <div className="actions">
        <button className="hero-main" disabled={busy} onClick={() => (ready ? play(featured) : openGame(featured.id))}>
          {ready ? <><Play size={15} fill="currentColor" /> Play</> : 'Set Up'}
        </button>
        <button className="hero-alt" onClick={() => openGame(featured.id)}>View Game</button>
      </div>
    </Hero> : <Hero game={fresh!.game ?? fresh!.title} label="Featured">
      <h2>{fresh!.game ?? fresh!.title}</h2>
      <p>{fresh!.console} · {newGameStatus(fresh!, emulator)}</p>
      <div className="actions"><button className="hero-main" onClick={() => openNewGame(fresh!.id)}>View Game</button></div>
    </Hero>}
    {games.length > 1 && <div className="dots" role="group" aria-label="Recent playthroughs">{games.slice(0, 5).map(g =>
      <button key={g.id} aria-label={`Feature ${g.name}`} aria-pressed={g.id === featured?.id} onClick={() => setPick(g.id)} />)}</div>}

    <section aria-labelledby="library-title">
      <div className="section-head"><h2 id="library-title">Your Library</h2><button className="link" onClick={openGames}>See all <ChevronRight size={15} /></button></div>
      <div className="row">
        {games.map(g => <GameTile key={g.id} save={g} saves={games} file={files[g.id]} emulator={emulator} open={openGame} />)}
        {newGames.map(g => <RomTile key={g.id} rom={g} emulator={emulator} open={openNewGame} />)}
        <button className="tile-game add" disabled={busy} onClick={addGame} aria-label="Add a game"><span className="cover"><Plus size={30} /></span><span className="name">Add Game</span></button>
      </div>
    </section>

    {arrivals.length > 0 && <section aria-labelledby="arrivals-title">
      <div className="section-head"><h2 id="arrivals-title">Resting in your Bank</h2><button className="link" onClick={openPokemon}>All {state.bank.entries.length} <ChevronRight size={15} /></button></div>
      <div className="meadow">{arrivals.map(e => <button key={e.id} className="friend" onClick={openPokemon}
        aria-label={`${e.nickname?.trim() || e.speciesName}, level ${e.level}`} title={`${e.nickname?.trim() || e.speciesName} · Lv. ${e.level} · from ${e.sourceName}`}>
        <Sprite box look={e} />{e.shiny && <Shiny />}</button>)}</div>
    </section>}

    <div className="quick">
      <button onClick={openTransfer}><ArrowLeftRight /><span><strong>Move Pokémon</strong><small>Between your saves and the Bank</small></span></button>
      <button onClick={openPokemon}><PokeBall size={22} /><span><strong>Atlas Bank</strong><small>{state.bank.entries.length ? `${state.bank.entries.length} Pokémon` : 'Room for a friend'}</small></span></button>
      <button disabled={busy} onClick={importSave}><Plus /><span><strong>Import a save</strong><small>Continue where you left off</small></span></button>
    </div>
  </>;
}
