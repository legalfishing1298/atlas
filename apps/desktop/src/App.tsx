import { useCallback, useEffect, useState } from 'react';
import {
  addGame, cancelImport, locateEmulator, chooseRom, confirmImport, discardSession, emulatorStatus, finishSession, gameFiles, gameLibrary, onDropHover,
  onGamesAdded, isNative, playGame, playNew, prepareImport, request, reviewNewGameSave, reviewScannedSave, setupStatus,
  type Emulators, type GameFile, type ImportPreview, type LibraryGame, type PlayResult, type Save, type State,
} from './api';
import { Dialog, SpriteVersion } from './components';
import { Handheld } from './art';
import { SECTIONS, Sidebar, type Section } from './shell/Sidebar';
import { AddGame } from './screens/AddGame';
import { Profile } from './screens/Profile';
import { Events } from './screens/Events';
import { LivingDex } from './screens/Planned';
import { useGamepadNavigation } from './gamepad';
import { Collection } from './screens/Collection';
import { Game } from './screens/Game';
import { NewGame } from './screens/NewGame';
import { Home } from './screens/Home';
import { ActivityLog, Games } from './screens/Library';
import { Preferences, type Theme } from './screens/Preferences';
import { Setup } from './screens/Setup';
import { Transfer } from './screens/Transfer';

export type Screen = Section | 'game' | 'newgame' | 'addgame' | 'profile' | 'setup';
/** The sidebar section each inner screen belongs to. */
const PARENT: Partial<Record<Screen, Section>> = { game: 'games', newgame: 'games', addgame: 'games', setup: 'settings' };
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
    const dolphin = status?.adapters?.find(a => a.name === 'Dolphin');
    const azahar = status?.adapters?.find(a => a.name === 'Azahar');
    setEmulator({ mgba: !!status?.available, melonds: !!melon?.available, dolphin: !!dolphin?.available, azahar: !!azahar?.available,
      eden: !!status?.adapters?.find(a => a.name === 'Eden')?.available });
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
  const [profileId, setProfileId] = useState('');
  const [profileFrom, setProfileFrom] = useState<Screen>('pokemon');
  const [scenery, setScenery] = useState(() => localStorage.getItem('atlas.scenery') !== 'off');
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
      // The iPhone app has no desktop emulators to set up; its setup arrives with in-app gameplay.
      if (!isNative() && !(await setupStatus())?.completed) setScreen('setup');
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
    localStorage.setItem('atlas.scenery', scenery ? 'on' : 'off');
    document.documentElement.dataset.scenery = scenery ? 'on' : 'off';
  }, [scenery]);
  useEffect(() => {
    localStorage.setItem('atlas.theme', theme);
    if (theme === 'system') delete document.documentElement.dataset.theme;
    else document.documentElement.dataset.theme = theme;
  }, [theme]);

  const go = useCallback((next: Screen) => { setTarget({}); setError(''); setNotice(''); setScreen(next); window.scrollTo?.(0, 0); }, []);
  useEffect(() => {
    const onTab = (e: Event) => {
      const at = SECTIONS.findIndex(([id]) => id === (PARENT[screen] ?? screen));
      go(SECTIONS[(Math.max(at, 0) + (e as CustomEvent<number>).detail + SECTIONS.length) % SECTIONS.length]![0]);
    };
    window.addEventListener('atlas:tab', onTab);
    return () => window.removeEventListener('atlas:tab', onTab);
  }, [screen, go]);

  const openGame = (id: string) => { go('game'); setGameId(id); };
  const openNewGame = (id: string) => { go('newgame'); setNewGameId(id); };
  const openBoxes = (save: string) => { go('transfer'); setTarget({ save }); };
  const openProfile = (atlasId: string) => { setProfileFrom(screen); go('profile'); setProfileId(atlasId); };
  const addLibraryGame = () => run(async () => {
    const added = await addGame();
    if (added) { await refresh(); setScreen('games'); setNotice(`Added ${added.title}.`); }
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
  const reviewWaiting = (rom: LibraryGame, id: string) => run(async () => {
    setImporting(await reviewNewGameSave(rom.id, id));
    setName((rom.game ?? rom.title).slice(0, 60));
  });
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
  const newRom = library.find(g => g.id === newGameId);
  const newGames = library.filter(g => g.saves.length === 0);
  const current = screen === 'profile' ? (PARENT[profileFrom] ?? profileFrom as Section) : PARENT[screen] ?? screen as Section;
  const rom = (save: Save) => library.find(g => g.saves.includes(save.id));

  return <SpriteVersion.Provider value={sprites}>
    <div className="app" data-section={current}>
    <Sidebar current={current} go={go} />
    <main data-gamepad-screen={screen}>
      {!['home', 'game', 'newgame', 'addgame', 'profile'].includes(screen) && <button className="sr-back" data-gamepad-back onClick={() => go(PARENT[screen] && PARENT[screen] !== screen ? PARENT[screen]! : 'home')}>Back</button>}
      {state?.needsAttention && <p role="alert" className="error center">An interrupted transfer needs attention. Transfers are paused.</p>}
      {error && !importing && <p role="alert" className="error center">{error}</p>}
      {notice && <p role="status" className="toast">{notice}</p>}
      {state && screen === 'home' && <Home state={state} files={files} newGames={newGames} emulator={emulator} busy={busy} play={play} openGame={openGame} openNewGame={openNewGame} addGame={addLibraryGame} importSave={addSave}
        openGames={() => go('games')} openTransfer={() => go('transfer')} openPokemon={() => go('pokemon')} />}
      {state && screen === 'games' && <Games state={state} files={files} newGames={newGames} emulator={emulator} openGame={openGame} openNewGame={openNewGame} addGame={() => go('addgame')} importSave={addSave} busy={busy} />}
      {screen === 'addgame' && <AddGame emulator={emulator} busy={busy || dropping} browse={addLibraryGame} importSave={addSave} openSetup={() => go('setup')} back={() => go('games')} />}
      {screen === 'newgame' && newRom && <NewGame rom={newRom} emulator={emulator} busy={busy} start={() => startNew(newRom)} importSave={addSave} reviewWaiting={id => reviewWaiting(newRom, id)} back={() => go('games')} />}
      {state && screen === 'game' && game && <Game save={game} state={state} setState={setState} rom={rom(game)} file={files[game.id]} emulator={emulator} busy={busy}
        startNew={startNew} reviewWaiting={reviewWaiting} openSave={openGame} back={() => go('games')} notify={setNotice}
        play={() => play(game)} openBoxes={() => openBoxes(game.id)}
        chooseFile={() => run(async () => { if (await chooseRom(game.id)) await refresh(); })}
        finish={() => run(async () => settle(await finishSession(game.id)))}
        discard={() => run(async () => { setState(await discardSession(game.id)); })} />}
      {state && screen === 'pokemon' && <Collection state={state} setState={setState} move={bank => { go('transfer'); setTarget({ bank }); }} openProfile={openProfile} refresh={() => void refresh()} />}
      {state && screen === 'transfer' && <Transfer state={state} setState={setState} initialSave={target.save} initialBank={target.bank} openProfile={openProfile} />}
      {screen === 'profile' && profileId && <Profile atlasId={profileId} back={() => go(profileFrom)} backLabel={profileFrom === 'transfer' ? 'Transfer' : 'Pokémon'} setState={setState} />}
      {state && screen === 'livingdex' && <LivingDex state={state} />}
      {state && screen === 'events' && <Events state={state} setState={setState} />}
      {state && screen === 'activity' && <ActivityLog state={state} />}
      {screen === 'settings' && <Preferences theme={theme} setTheme={setTheme} emulator={emulator} melonPath={melonPath} spritesChanged={() => setSprites(v => v + 1)}
        locate={name => run(async () => { if (await locateEmulator(name)) await checkEmulators(); })} openSetup={() => go('setup')} scenery={scenery} setScenery={setScenery} />}
      {screen === 'setup' && <Setup added={() => void refresh()} done={() => { void checkEmulators(); go('home'); }}
        reviewSave={(id, saveName) => run(async () => { setImporting(await reviewScannedSave(id)); setName(saveName); })} />}
    </main>
    </div>

    {dropping && <div className="drop-target" aria-hidden="true"><Handheld size={150} busy /><p>Drop to add it to your games</p></div>}

    <p className="hints" aria-hidden="true"><b>A</b> Select <b>B</b> Back <b>L1 R1</b> Sections</p>

    {running && <div className="playing" role="status">
      <Handheld size={120} busy />
      <h2>{running.game} is running</h2>
      <p>Save inside the game, then quit the emulator (⌘Q on Mac) to return to Atlas.</p>
    </div>}

    {importing && <Dialog title="Add save" busy={busy} confirm="Add" disabled={importing.duplicate || !name.trim()}
      onClose={() => { void cancelImport(importing.token); setImporting(undefined); setError(''); }}
      onConfirm={() => run(async () => {
        setState(await confirmImport(importing.token, name));
        setImporting(undefined);
        await refresh();
        if (screen !== 'setup') setScreen('games');
        else setNotice('Save added.');
      })}>
      <p>{importing.review.gameName} · Trainer {importing.review.trainer}</p>
      {importing.duplicate && <p>This save is already in Atlas.</p>}
      <label>Name<input value={name} maxLength={60} onChange={e => setName(e.target.value)} /></label>
      {error && <p role="alert" className="error">{error}</p>}
    </Dialog>}
  </SpriteVersion.Provider>;
}
