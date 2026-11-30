import { ArrowLeftRight, ChevronRight, Download, Play, Plus } from 'lucide-react';
import { useEffect, useState, type ReactNode } from 'react';
import type { BankEntry, GameFile, LibraryGame, Save, State } from '../api';
import { Cover, daytime, gameVars, Handheld, Mascot, PokeBall, Scene, useGameArt } from '../art';
import { Empty, Shiny, Sprite } from '../components';
import { CONSOLE_NAMES, consoleOf, lookFor, newGameStatus, status, type Emulators } from '../games';

/** Most recently played first, then most recently added. */
export const byRecency = (saves: Save[], files: Record<string, GameFile>) =>
  [...saves].reverse().sort((a, b) => (files[b.id]?.lastPlayed ?? 0) - (files[a.id]?.lastPlayed ?? 0));

/** Little true things, shown one at a time on the lower screen. */
const TIPS = [
  'Psst… L and R hop between sections.',
  'Dragging only stages a move. Nothing goes anywhere until you confirm.',
  'Atlas takes a backup before it changes a save.',
  'Party Pokémon stay with their trainer. Only boxed Pokémon travel.',
  'Shiny Pokémon keep their sparkle here too ✦',
  'Point at a game and it jumps into the spotlight.',
];

function Tip() {
  const [at, setAt] = useState(() => Math.floor(Math.random() * TIPS.length));
  useEffect(() => { const t = setInterval(() => setAt(i => (i + 1) % TIPS.length), 9000); return () => clearInterval(t); }, []);
  return <p className="tip" aria-live="off"><span className="tip-tag">Tip</span><span key={at} className="tip-text">{TIPS[at]}</span></p>;
}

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
/**
 * A game's banner. With the game's own cover art: that art fills the background (softened) and stands sharp beside
 * the title. Without it: Atlas's drawn landscape in the game's colours and its cover Pokémon from the sprite files.
 */
export function Hero({ game, label, children, extra }: { game: string | null | undefined; label: string; children: ReactNode; extra?: ReactNode }) {
  const look = lookFor(game);
  const art = useGameArt(game);
  return <section className={art ? 'hero with-art' : 'hero'} aria-label={label} style={gameVars(game)}>
    {art ? <>
      <div className="hero-art" style={{ backgroundImage: `url(${art})` }} aria-hidden="true" />
      <img key={art.length} className="hero-cover" src={art} alt="" draggable={false} onLoad={e => e.currentTarget.classList.toggle('pixel', e.currentTarget.naturalWidth <= 64)} />
    </> : art === null && <>
      <Scene accent={look.accent} deep={look.deep} />
      <Mascot key={look.mascot} species={look.mascot} />
    </>}
    <div className="hero-text">{children}</div>
    {extra}
  </section>;
}

export function GameTile({ save, saves, file, emulator, open, select, selected }: {
  save: Save; saves: Save[]; file?: GameFile; emulator: Emulators; open: (id: string) => void; select?: () => void; selected?: boolean;
}) {
  const twin = saves.filter(s => s.game === save.game).length > 1;
  const line = status(save, file, emulator);
  return <button className={selected ? 'tile-game selected' : 'tile-game'} onClick={() => open(save.id)} onMouseEnter={select} onFocus={select}
    aria-label={`${save.game}, ${save.name}, ${line}`} style={gameVars(save.game)}>
    <Cover game={save.game} />
    <span className="name">{save.game}{twin && <em> · {save.name}</em>}</span>
    <small>{CONSOLE_NAMES[consoleOf(save.game)]}</small>
    <small>{line}</small>
  </button>;
}

export function RomTile({ rom, emulator, open, select, selected }: { rom: LibraryGame; emulator: Emulators; open: (id: string) => void; select?: () => void; selected?: boolean }) {
  const line = newGameStatus(rom, emulator);
  const name = rom.game ?? rom.title;
  return <button className={selected ? 'tile-game selected' : 'tile-game'} onClick={() => open(rom.id)} onMouseEnter={select} onFocus={select}
    aria-label={`${name}, new game, ${line}`} style={gameVars(name)}>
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
  // Like a console's home menu: pointing at a game (hover, focus or a controller) brings it into the spotlight.
  const [pick, setPick] = useState<string>();
  const featured = games.find(g => g.id === pick) ?? (newGames.some(g => g.id === pick) ? undefined : games[0]);
  const fresh = newGames.find(g => g.id === pick) ?? (featured ? undefined : newGames[0]);
  if (!featured && !fresh) return <InsertGame busy={busy} addGame={addGame} importSave={importSave} />;
  const file = featured && files[featured.id];
  const ready = !!file?.found && !featured?.session;
  const trainer = (featured ?? games[0])?.trainer?.trim();
  const arrivals: BankEntry[] = [...state.bank.entries].sort((a, b) => b.addedUtc?.localeCompare(a.addedUtc ?? '') ?? 0).slice(0, 14);
  const spot = featured?.game ?? fresh?.game ?? fresh?.title;
  const look = lookFor(spot);
  return <div className="home" style={gameVars(spot)}>
    <div className="top-screen">
    <span className="grille left" aria-hidden="true" /><span className="grille right" aria-hidden="true" />
    {featured ? <Hero game={featured.game} label="Featured">
      <p className="hero-greeting">{GREETINGS[daytime()]}, {trainer || 'Trainer'}</p>
      <h1 key={featured.id} className="pop-in">{featured.game}</h1>
      <p>{[featured.name, look.region, status(featured, file, emulator)].filter(Boolean).join(' · ')}</p>
      <div className="actions">
        <button className="hero-main" disabled={busy} onClick={() => (ready ? play(featured) : openGame(featured.id))}>
          {ready ? <><Play size={16} fill="currentColor" /> Play</> : 'Set Up'}
        </button>
        <button className="hero-alt" onClick={() => openGame(featured.id)}>View Game</button>
      </div>
    </Hero> : <Hero game={spot} label="Featured">
      <p className="hero-greeting">{GREETINGS[daytime()]}, {trainer || 'Trainer'}</p>
      <h1 key={fresh!.id} className="pop-in">{spot}</h1>
      <p>{fresh!.console} · {newGameStatus(fresh!, emulator)}</p>
      <div className="actions"><button className="hero-main" onClick={() => openNewGame(fresh!.id)}>View Game</button></div>
    </Hero>}
    </div>
    <div className="hinge" aria-hidden="true"><i /><i /></div>

    <div className="bottom-screen">
    <section className="carousel" aria-labelledby="library-title">
      <div className="section-head"><h2 id="library-title">Your Library</h2><button className="link" onClick={openGames}>See all <ChevronRight size={15} /></button></div>
      <div className="shelf">
        {games.map(g => <GameTile key={g.id} save={g} saves={games} file={files[g.id]} emulator={emulator} open={openGame}
          select={() => setPick(g.id)} selected={g.id === featured?.id} />)}
        {newGames.map(g => <RomTile key={g.id} rom={g} emulator={emulator} open={openNewGame} select={() => setPick(g.id)} selected={g.id === fresh?.id} />)}
        <button className="tile-game add" disabled={busy} onClick={addGame} aria-label="Add a game"><span className="cover"><Plus size={34} /></span><span className="name">Add Game</span></button>
      </div>
    </section>

    <div className="home-row">
      <div className="bubbles">
        <button className="b-transfer" onClick={openTransfer} aria-label="Move Pokémon"><span className="bubble"><ArrowLeftRight /></span><span>Move Pokémon</span></button>
        <button className="b-bank" onClick={openPokemon} aria-label="Your Pokémon"><span className="bubble"><PokeBall size={26} /></span><span>Your Pokémon</span></button>
        <button className="b-import" disabled={busy} onClick={importSave} aria-label="Import a save"><span className="bubble"><Download /></span><span>Import Save</span></button>
      </div>
      <section className="meadow-card" aria-labelledby="arrivals-title">
        <div className="section-head"><h2 id="arrivals-title">Atlas Bank</h2><button className="link" onClick={openPokemon}>{arrivals.length ? `All ${state.bank.entries.length}` : 'Open'} <ChevronRight size={15} /></button></div>
        {arrivals.length > 0
          ? <div className="meadow">{arrivals.map((e, i) => <button key={e.id} className="friend" onClick={openPokemon} style={{ animationDelay: `${(i % 7) * 0.35}s` }}
            aria-label={`${e.nickname?.trim() || e.speciesName}, level ${e.level}`} title={`${e.nickname?.trim() || e.speciesName} · Lv. ${e.level} · from ${e.sourceName}`}>
            <Sprite box look={e} />{e.shiny && <Shiny />}</button>)}</div>
          : <p className="muted">There’s room for another friend. Move Pokémon here from a save.</p>}
      </section>
    </div>
    <Tip />
    </div>
  </div>;
}
