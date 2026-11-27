import { Activity, ArrowLeftRight, Box, ChevronLeft, Gamepad2, Settings } from 'lucide-react';
import { useEffect, useState } from 'react';
import { cancelImport, confirmImport, prepareImport, request, type ImportPreview, type State } from './api';
import { Dialog, SpriteVersion } from './components';
import { useGamepadNavigation } from './gamepad';
import { Collection } from './screens/Collection';
import { Home } from './screens/Home';
import { ActivityLog, Games } from './screens/Library';
import { Preferences, type Theme } from './screens/Preferences';
import { Transfer } from './screens/Transfer';

export type Screen = 'home' | 'games' | 'collection' | 'transfer' | 'activity' | 'settings';
const SECTIONS = [
  ['games', 'Games', Gamepad2], ['collection', 'Collection', Box], ['transfer', 'Transfers', ArrowLeftRight],
  ['activity', 'Activity', Activity], ['settings', 'Settings', Settings],
] as const;

export function App() {
  useGamepadNavigation();
  const [screen, setScreen] = useState<Screen>('home');
  const [state, setState] = useState<State>();
  const [target, setTarget] = useState<{ save?: string; bank?: string }>({});
  const [importing, setImporting] = useState<ImportPreview>();
  const [name, setName] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [theme, setTheme] = useState<Theme>(() => (localStorage.getItem('atlas.theme') as Theme) || 'system');
  const [sprites, setSprites] = useState(0);

  const run = async (task: () => Promise<void>) => {
    setBusy(true); setError('');
    try { await task(); } catch (e) { setError(e instanceof Error ? e.message : String(e)); } finally { setBusy(false); }
  };
  useEffect(() => { void run(async () => setState(await request<State>('state'))); }, []);
  useEffect(() => {
    localStorage.setItem('atlas.theme', theme);
    if (theme === 'system') delete document.documentElement.dataset.theme;
    else document.documentElement.dataset.theme = theme;
  }, [theme]);

  const go = (next: Screen) => { setTarget({}); setError(''); setScreen(next); };
  const openSave = (save: string) => { setTarget({ save }); setScreen('transfer'); };
  const addSave = () => run(async () => {
    const preview = await prepareImport();
    if (preview) { setImporting(preview); setName(preview.filename.replace(/\.[^.]+$/, '').slice(0, 60)); }
  });
  const title = SECTIONS.find(([id]) => id === screen)?.[1];

  return <SpriteVersion.Provider value={sprites}>
    {screen !== 'home' && <header className="topbar">
      <button className="quiet" data-gamepad-back onClick={() => go('home')}><ChevronLeft size={16} /> Home</button>
      <h1>{title}</h1>
      <nav aria-label="Sections">{SECTIONS.map(([id, label, Icon]) =>
        <button key={id} className="icon" aria-label={label} title={label} aria-current={screen === id ? 'page' : undefined} onClick={() => go(id)}><Icon size={17} /></button>)}</nav>
    </header>}
    <main>
      {state?.needsAttention && <p role="alert" className="error center">An interrupted transfer needs attention. Transfers are paused.</p>}
      {error && !importing && <p role="alert" className="error center">{error}</p>}
      {screen === 'home' && <Home state={state} go={go} openSave={openSave} addSave={addSave} busy={busy} />}
      {state && screen === 'games' && <Games state={state} openSave={openSave} addSave={addSave} busy={busy} />}
      {state && screen === 'collection' && <Collection state={state} move={bank => { setTarget({ bank }); setScreen('transfer'); }} />}
      {state && screen === 'transfer' && <Transfer state={state} setState={setState} initialSave={target.save} initialBank={target.bank} />}
      {state && screen === 'activity' && <ActivityLog state={state} />}
      {screen === 'settings' && <Preferences theme={theme} setTheme={setTheme} spritesChanged={() => setSprites(v => v + 1)} />}
    </main>

    {importing && <Dialog title="Add save" busy={busy} confirm="Add" disabled={importing.duplicate || !name.trim()}
      onClose={() => { void cancelImport(importing.token); setImporting(undefined); setError(''); }}
      onConfirm={() => run(async () => {
        setState(await confirmImport(importing.token, name));
        setImporting(undefined);
        setScreen('games');
      })}>
      <p>{importing.review.gameName} · Trainer {importing.review.trainer}</p>
      {importing.duplicate && <p>This save is already in Atlas.</p>}
      <label>Name<input value={name} maxLength={60} onChange={e => setName(e.target.value)} /></label>
      {error && <p role="alert" className="error">{error}</p>}
    </Dialog>}
  </SpriteVersion.Provider>;
}
