import { CloudOff, Settings } from 'lucide-react';
import { useCallback, useEffect, useState } from 'react';
import {
  addGame, cancelImport, locateEmulator, chooseRom, confirmImport, discardSession, emulatorStatus, finishSession, gameFiles, gameLibrary, onDropHover,
  onGamesAdded, playGame, playNew, prepareImport, request, reviewScannedSave, setupStatus,
  type Emulators, type GameFile, type ImportPreview, type LibraryGame, type PlayResult, type Save, type State,
} from './api';
import { Dialog, SpriteVersion } from './components';
import { useGamepadNavigation } from './gamepad';
import { Collection } from './screens/Collection';
import { Game } from './screens/Game';
import { NewGame } from './screens/NewGame';
import { Cartridge } from './art';
import { Home } from './screens/Home';
import { ActivityLog, Games } from './screens/Library';
import { Preferences, type Theme } from './screens/Preferences';
import { Setup } from './screens/Setup';
import { Transfer } from './screens/Transfer';

export type Screen = 'home' | 'library' | 'game' | 'newgame' | 'collection' | 'transfer' | 'activity' | 'settings' | 'setup';
const TABS = [['home', 'Home'], ['library', 'Library'], ['collection', 'Collection'], ['transfer', 'Transfers'], ['activity', 'Activity']] as const;
const message = (e: unknown) => (e instanceof Error ? e.message : String(e));

export function App() {
  useGamepadNavigation();
  const [screen, setScreen] = useState<Screen>('home');
  const [state, setState] = useState<State>();
  const [files, setFiles] = useState<Record<string, GameFile>>({});
  const [emulator, setEmulator] = useState<Emulators>({ mgba: false, melonds: false });
  const [library, setLibrary] = useState<LibraryGame[]>([]);
  const [newGameId, setNewGameId] = useState('');
  const [melonPath, setMelonPath] = useState<string | null>(null);
  const checkEmulators = useCallback(async () => {
    const status = await emulatorStatus();
    const melon = status?.adapters?.find(a => a.name === 'melonDS');
    setEmulator({ mgba: !!status?.available, melonds: !!melon?.available });
    setMelonPath(melon?.path ?? null);
  }, []);
  const [dropping, setDropping] = useState(false);
  const [gameId, setGameId] = useState('');
  const [target, setTarget] = useState<{ save?: string; bank?: string }>({});
  const [running, setRunning] = useState<{ game: string | null }>();
  const [importing, setImporting] = useState<ImportPreview>();
  const [name, setName] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [cloud, setCloud] = useState(false);
  const [theme, setTheme] = useState<Theme>(() => (localStorage.getItem('atlas.theme') as Theme) || 'system');
  const [sprites, setSprites] = useState(0);

  const run = async (task: () => Promise<void>) => {
    setBusy(true); setError(''); setNotice('');
    try { await task(); } catch (e) { setError(message(e)); } finally { setBusy(false); }
  };
  const refresh = useCallback(async () => {
    setState(await request<State>('state'));
    setFiles((await gameFiles()) ?? {});
    setLibrary((await gameLibrary()) ?? []);
  }, []);
  useEffect(() => {
    void run(async () => {
      await refresh();
      await checkEmulators();
      // First run: guided setup until the user finishes it once (re-openable from Settings).
      if (!(await setupStatus())?.completed) setScreen('setup');
    });
  }, [refresh]);
  // Game files dropped on the window: the host checks and registers them, then reports back.
  useEffect(() => {
    const stop = [onDropHover(setDropping), onGamesAdded(({ added, errors }) => {
      void refresh();
      setNotice(added.length ? `Added ${added.map(g => g.title).join(', ')}.` : '');
      setError(errors.join(' '));
    })];
    return () => { stop.forEach(p => void p.then(unlisten => unlisten())); };
  }, [refresh]);
  useEffect(() => {
    localStorage.setItem('atlas.theme', theme);
    if (theme === 'system') delete document.documentElement.dataset.theme;
    else document.documentElement.dataset.theme = theme;
  }, [theme]);

  const go = useCallback((next: Screen) => { setTarget({}); setError(''); setNotice(''); setCloud(false); setScreen(next); window.scrollTo?.(0, 0); }, []);
  useEffect(() => {
    const onTab = (e: Event) => {
      const at = TABS.findIndex(([id]) => id === (screen === 'game' ? 'library' : screen));
      go(TABS[(Math.max(at, 0) + (e as CustomEvent<number>).detail + TABS.length) % TABS.length]![0]);
    };
    window.addEventListener('atlas:tab', onTab);
    return () => window.removeEventListener('atlas:tab', onTab);
  }, [screen, go]);

  const openGame = (id: string) => { go('game'); setGameId(id); };
  const openNewGame = (id: string) => { go('newgame'); setNewGameId(id); };
  const openBoxes = (save: string) => { go('transfer'); setTarget({ save }); };
  const addLibraryGame = () => run(async () => {
    const added = await addGame();
    if (added) { await refresh(); setNotice(`Added ${added.title}.`); }
  });
  // A game with no save: whatever it saves comes back through the same import review as a chosen file.
  const startNew = (rom: LibraryGame) => run(async () => {
    const name = rom.game ?? rom.title;
    setRunning({ game: name });
    document.documentElement.dataset.playing = 'true';
    try {
      const result = await playNew(rom.id);
      if (result.outcome === 'saved') { setImporting(result.import); setName(`${name}`.slice(0, 60)); }
      else setNotice('No in-game save was made, so nothing was added.');
    } finally { setRunning(undefined); delete document.documentElement.dataset.playing; await refresh(); }
  });
  const addSave = () => run(async () => {
    const preview = await prepareImport();
    if (preview) { setImporting(preview); setName(preview.filename.replace(/\.[^.]+$/, '').slice(0, 60)); }
  });
  // Reports only what the host confirmed after the emulator closed.
  const settle = async (result: PlayResult) => {
    setState(result.state);
    if (result.outcome === 'refused') setError(result.message ?? 'The played save was not accepted.');
    else setNotice(result.outcome === 'updated'
      ? `Progress saved.${result.missing.length ? ` No longer in the save: ${result.missing.join(', ')}.` : ''}`
      : 'No new in-game save, so nothing changed.');
    setFiles((await gameFiles()) ?? {});
  };
  const play = (save: Save) => run(async () => {
    setRunning(save);
    document.documentElement.dataset.playing = 'true';
    try { await settle(await playGame(save.id)); }
    catch (e) { await refresh(); throw e; }
    finally { setRunning(undefined); delete document.documentElement.dataset.playing; }
  });

  const game = state?.saves.find(s => s.id === gameId);
  const rom = library.find(g => g.id === newGameId);
  const newGames = library.filter(g => g.saves.length === 0);
  const current = screen === 'game' || screen === 'newgame' ? 'library' : screen;

  return <SpriteVersion.Provider value={sprites}>
    <header className="bar">
      <button className="mark" aria-label="Atlas home" onClick={() => go('home')}><img src="/atlas-logo.png" alt="" /></button>
      <nav aria-label="Sections">{TABS.map(([id, label]) =>
        <button key={id} aria-current={current === id ? 'page' : undefined} onClick={() => go(id)}>{label}</button>)}</nav>
      <div className="tools">
        <button className="round" aria-label="Sync status" aria-expanded={cloud} onClick={() => setCloud(!cloud)}><CloudOff size={18} /></button>
        <button className="round" aria-label="Settings" aria-current={screen === 'settings' ? 'page' : undefined} onClick={() => go('settings')}><Settings size={18} /></button>
        {cloud && <p className="popover" role="status">Saved on this device only. Google Drive sync isn’t available yet.</p>}
      </div>
    </header>

    <main data-gamepad-screen={screen}>
      {screen !== 'home' && <button className="sr-back" data-gamepad-back onClick={() => go(screen === 'game' || screen === 'newgame' ? 'library' : 'home')}>Back</button>}
      {state?.needsAttention && <p role="alert" className="error center">An interrupted transfer needs attention. Transfers are paused.</p>}
      {error && !importing && <p role="alert" className="error center">{error}</p>}
      {notice && <p role="status" className="muted center">{notice}</p>}
      {state && screen === 'home' && <Home state={state} files={files} newGames={newGames} emulator={emulator} busy={busy} play={play} openGame={openGame} openNewGame={openNewGame} addGame={addLibraryGame} importSave={addSave} />}
      {state && screen === 'library' && <Games state={state} files={files} newGames={newGames} emulator={emulator} openGame={openGame} openNewGame={openNewGame} addGame={addLibraryGame} importSave={addSave} busy={busy} />
      }
      {screen === 'newgame' && rom && <NewGame rom={rom} emulator={emulator} busy={busy} start={() => startNew(rom)} importSave={addSave} />}
      {screen === 'game' && game && <Game save={game} file={files[game.id]} emulator={emulator} busy={busy}
        play={() => play(game)} openBoxes={() => openBoxes(game.id)}
        chooseFile={() => run(async () => { if (await chooseRom(game.id)) setFiles(await gameFiles()); })}
        finish={() => run(async () => settle(await finishSession(game.id)))}
        discard={() => run(async () => { setState(await discardSession(game.id)); })} />}
      {state && screen === 'collection' && <Collection state={state} move={bank => { go('transfer'); setTarget({ bank }); }} />}
      {state && screen === 'transfer' && <Transfer state={state} setState={setState} initialSave={target.save} initialBank={target.bank} />}
      {state && screen === 'activity' && <ActivityLog state={state} />}
      {screen === 'settings' && <Preferences theme={theme} setTheme={setTheme} emulator={emulator} melonPath={melonPath} spritesChanged={() => setSprites(v => v + 1)}
        locate={name => run(async () => { if (await locateEmulator(name)) await checkEmulators(); })} openSetup={() => go('setup')} />}
      {screen === 'setup' && <Setup added={() => void refresh()} done={() => { void checkEmulators(); go('home'); }}
        reviewSave={(id, saveName) => run(async () => { setImporting(await reviewScannedSave(id)); setName(saveName); })} />}
    </main>

    {dropping && <div className="drop-target" aria-hidden="true"><Cartridge blank /><p>Drop to add to your Library</p></div>}

    <p className="hints" aria-hidden="true"><b>A</b> Select <b>B</b> Back <b>L1 R1</b> Tabs</p>

    {running && <div className="playing" role="status">
      <h2>{running.game} is running</h2>
      <p>Save inside the game, then quit the emulator (⌘Q on Mac) to return to Atlas.</p>
    </div>}

    {importing && <Dialog title="Add save" busy={busy} confirm="Add" disabled={importing.duplicate || !name.trim()}
      onClose={() => { void cancelImport(importing.token); setImporting(undefined); setError(''); }}
      onConfirm={() => run(async () => {
        setState(await confirmImport(importing.token, name));
        setImporting(undefined);
        await refresh();
        if (screen !== 'setup') setScreen('library');
        else setNotice('Save added.');
      })}>
      <p>{importing.review.gameName} · Trainer {importing.review.trainer}</p>
      {importing.duplicate && <p>This save is already in Atlas.</p>}
      <label>Name<input value={name} maxLength={60} onChange={e => setName(e.target.value)} /></label>
      {error && <p role="alert" className="error">{error}</p>}
    </Dialog>}
  </SpriteVersion.Provider>;
}
