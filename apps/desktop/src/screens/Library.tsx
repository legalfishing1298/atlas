import { Heart, LayoutGrid, List, Plus, Search } from 'lucide-react';
import { useState } from 'react';
import type { GameFile, LibraryGame, State } from '../api';
import { Cover, PokeBall } from '../art';
import { Empty } from '../components';
import { consoleOf, newGameStatus, status, type ConsoleId, type Emulators } from '../games';
import { InsertGame } from './Home';

const count = (n: number, noun: string) => `${n} ${noun}${n === 1 ? '' : 's'}`;
const stored = (key: string) => { try { return JSON.parse(localStorage.getItem(key) ?? '[]') as string[]; } catch { return []; } };

/** Every game: playthroughs and game files not started yet. Favourites are a view preference on this device. */
export function Games({ state, files, newGames, emulator, openGame, openNewGame, addGame, importSave, busy }: {
  state: State; files: Record<string, GameFile>; newGames: LibraryGame[]; emulator: Emulators;
  openGame: (id: string) => void; openNewGame: (id: string) => void; addGame: () => void; importSave: () => void; busy: boolean;
}) {
  const [query, setQuery] = useState('');
  const [filter, setFilter] = useState<'all' | 'favorites' | ConsoleId>('all');
  const [view, setView] = useState(() => localStorage.getItem('atlas.view') ?? 'grid');
  const [sort, setSort] = useState<'name' | 'recent'>('name');
  const [favorites, setFavorites] = useState(() => stored('atlas.favoriteGames'));
  if (state.saves.length === 0 && newGames.length === 0) return <>
    <h1 className="page-title">Games</h1><InsertGame busy={busy} addGame={addGame} importSave={importSave} /></>;

  const all = [
    ...state.saves.map(s => {
      const twin = state.saves.filter(o => o.game === s.game).length > 1;
      const line = status(s, files[s.id], emulator);
      return { id: s.id, game: s.game ?? 'Unknown game', save: twin ? s.name : '', playthrough: s.name, line, played: files[s.id]?.lastPlayed ?? 0,
        console: consoleOf(s.game), label: `${s.game}, ${s.name}, ${line}`, open: () => openGame(s.id) };
    }),
    ...newGames.map(g => {
      const name = g.game ?? g.title;
      const line = newGameStatus(g, emulator);
      return { id: g.id, game: name, save: '', playthrough: '', line, played: 0, console: consoleOf(name), label: `${name}, new game, ${line}`, open: () => openNewGame(g.id) };
    }),
  ];
  const needle = query.trim().toLowerCase();
  const shown = all
    .filter(i => filter === 'all' || (filter === 'favorites' ? favorites.includes(i.id) : i.console === filter))
    .filter(i => `${i.game} ${i.playthrough}`.toLowerCase().includes(needle))
    .sort((a, b) => (sort === 'recent' ? b.played - a.played : 0) || a.game.localeCompare(b.game) || a.playthrough.localeCompare(b.playthrough));
  const consoles = (['GB', 'GBA', 'GC', 'DS', '3DS', 'Switch', 'Other'] as const).map(c => [c, all.filter(i => i.console === c).length] as const).filter(([, n]) => n > 0);
  const toggle = (id: string) => setFavorites(list => {
    const next = list.includes(id) ? list.filter(x => x !== id) : [...list, id];
    localStorage.setItem('atlas.favoriteGames', JSON.stringify(next));
    return next;
  });
  const show = (v: string) => { localStorage.setItem('atlas.view', v); setView(v); };
  const titles = new Set(all.map(i => i.game)).size;

  return <>
    <header className="page-head">
      <h1 className="page-title">Games</h1>
      <span className="muted">{count(titles, 'game')}{state.saves.length > 0 && ` · ${count(state.saves.length, 'save')}`}</span>
      <span className="spacer" />
      <label className="search"><Search size={15} /><input type="search" aria-label="Search games" placeholder="Search games" value={query} onChange={e => setQuery(e.target.value)} /></label>
      <span className="segmented" role="group" aria-label="Layout">
        <button aria-label="Grid" aria-pressed={view === 'grid'} onClick={() => show('grid')}><LayoutGrid size={16} /></button>
        <button aria-label="List" aria-pressed={view === 'list'} onClick={() => show('list')}><List size={16} /></button>
      </span>
      <button className="primary" disabled={busy} onClick={addGame}><Plus size={16} /> Add Game</button>
    </header>
    <div className="filters">
      <div className="chips" role="group" aria-label="Filter by console">
        <button aria-pressed={filter === 'all'} onClick={() => setFilter('all')}>All <i>{all.length}</i></button>
        {consoles.map(([c, n]) => <button key={c} aria-pressed={filter === c} onClick={() => setFilter(c)}>{c} <i>{n}</i></button>)}
        <button aria-pressed={filter === 'favorites'} onClick={() => setFilter('favorites')}><Heart size={13} /> Favourites <i>{favorites.filter(f => all.some(i => i.id === f)).length}</i></button>
      </div>
      <span className="spacer" />
      <select aria-label="Sort games" value={sort} onChange={e => setSort(e.target.value as 'name' | 'recent')}>
        <option value="name">By name</option><option value="recent">Recently played</option>
      </select>
      <button className="quiet" disabled={busy} onClick={importSave}>Import a Save…</button>
    </div>

    {shown.length === 0 ? (filter === 'favorites' && !needle
      ? <Empty art={<Heart className="beat" size={44} />} title="No favourites yet"><p>Tap the heart on a game to keep it close.</p></Empty>
      : <Empty art={<PokeBall size={44} />} title="Nothing in the tall grass"><p>No game matches that search.</p></Empty>)
      : <ul className={view === 'list' ? 'games as-list' : 'games'}>{shown.map(i => <li key={i.id}>
        <button className="tile-game" onClick={i.open} aria-label={i.label}>
          <Cover game={i.game} small={view === 'list'} />
          <span className="name">{i.game}{i.save && <em> · {i.save}</em>}</span>
          <small>{i.console === 'Other' ? '' : i.console}</small>
          <small>{i.line}</small>
        </button>
        <button className="fav" aria-label={`Favourite ${i.game}${i.playthrough ? `, ${i.playthrough}` : ''}`} aria-pressed={favorites.includes(i.id)} onClick={() => toggle(i.id)}><Heart size={15} /></button>
      </li>)}</ul>}
  </>;
}

const KIND: Record<string, string> = { deposit: 'moved to the Bank from', withdraw: 'moved into', release: 'was released from', 'bank-release': 'was released from', restore: 'was restored to', purge: 'was removed for good from' };
const PLACE = { 'bank-release': 'the Bank', restore: 'the Bank', purge: 'Released' } as Record<string, string>;
const OUTCOME = { committed: '', prepared: ' · unfinished', aborted: ' · not completed', conflict: ' · needs attention' };

export function Operations({ operations }: { operations: State['operations'] }) {
  return <ul className="list">{operations.map(o => <li key={o.id} className={o.status}>
    <span>{o.kind === 'update' ? `${o.saveName ?? 'A save'} was updated` : o.kind === 'event' ? `${o.eventTitle ?? 'An event'} was activated in ${o.saveName ?? 'a save'}` : `${o.speciesName} ${KIND[o.kind]} ${PLACE[o.kind] ?? o.saveName ?? 'a save'}`}{OUTCOME[o.status]}</span>
    <time dateTime={o.at}>{new Date(o.at).toLocaleString()}</time>
  </li>)}</ul>;
}

export function ActivityLog({ state }: { state: State }) {
  return <>
    <h1 className="page-title">Activity</h1>
    {state.operations.length === 0 ? <Empty art={<PokeBall size={44} />} title="Your journey is just beginning"><p>Transfers and saved play sessions will appear here.</p></Empty>
      : <Operations operations={state.operations} />}
  </>;
}
