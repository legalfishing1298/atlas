import { EdenSetup } from './EdenSetup';
import { Check, Cpu, Gamepad2, MonitorSmartphone, Volume2 } from 'lucide-react';
import { useEffect, useState } from 'react';
import { chooseSpritePack, isFullscreen, isNative, setFullscreen, spritePackStatus, type SpritePack } from '../api';
import { PokeBall } from '../art';
import { Tabs } from '../components';

export type Theme = 'system' | 'light' | 'dark';
type Tab = 'general' | 'emulation' | 'appearance' | 'about';
const TABS = [['general', 'General'], ['emulation', 'Emulation'], ['appearance', 'Appearance'], ['about', 'About']] as const;

export function Preferences({ theme, setTheme, spritesChanged, emulator, melonPath, locate, openSetup, scenery, setScenery }: {
  theme: Theme; setTheme: (t: Theme) => void; spritesChanged: () => void; emulator: { mgba: boolean; melonds: boolean; dolphin?: boolean; azahar?: boolean; eden?: boolean };
  melonPath: string | null; locate: (name: 'mGBA' | 'melonDS' | 'Dolphin' | 'Azahar' | 'Eden') => void; openSetup: () => void; scenery: boolean; setScenery: (on: boolean) => void;
}) {
  const [tab, setTab] = useState<Tab>('general');
  const [pack, setPack] = useState<SpritePack>();
  const [full, setFull] = useState(false);
  useEffect(() => { void Promise.resolve(isFullscreen()).then(v => setFull(!!v)).catch(() => {}); }, []);
  const [error, setError] = useState('');
  useEffect(() => { void Promise.resolve(spritePackStatus()).then(setPack).catch(e => setError(String(e))); }, []);
  const choose = async () => {
    setError('');
    try {
      const next = await chooseSpritePack();
      if (next) { setPack(next); spritesChanged(); }
    } catch (e) { setError(String(e)); }
  };
  const emulators = [
    ['mGBA', 'Game Boy, Color and Advance', emulator.mgba, emulator.mgba ? 'Ready' : 'Not installed'],
    ['melonDS', 'Nintendo DS · experimental', emulator.melonds, emulator.melonds ? `Ready${melonPath ? ` · ${melonPath}` : ''}` : 'Not found'],
    ['Dolphin', 'GameCube: Colosseum and XD · experimental', !!emulator.dolphin, emulator.dolphin ? 'Ready' : 'Not found'],
    ['Azahar', 'Nintendo 3DS: X to Ultra Moon · experimental', !!emulator.azahar, emulator.azahar ? 'Ready' : 'Not found'],
    ['Eden', 'Nintendo Switch · experimental', !!emulator.eden, emulator.eden ? 'Ready' : 'Not found'],
  ] as const;
  return <>
    <h1 className="page-title">Settings</h1>
    <Tabs label="Settings sections" tabs={TABS} value={tab} onChange={setTab} />
    {error && <p className="error" role="alert">{error}</p>}
    {tab === 'general' && <ul className="list settings">
      {!isNative() && <><li><span><strong>Setup</strong><small>Get emulators ready and bring in games and saves from a folder.</small></span>
        <button className="primary" onClick={openSetup}>Go to setup</button></li>
      <li><span><strong>Fullscreen</strong><small>Recommended on Steam Deck and TVs.</small></span>
        <button aria-pressed={full} onClick={async () => { try { await setFullscreen(!full); setFull(!full); } catch (e) { setError(String(e)); } }}>{full ? 'On' : 'Off'}</button></li></>}
      <li><span><Gamepad2 size={18} /><span><strong>Controller</strong><small>D-pad or stick to move, A to select, B to go back, L1 and R1 to switch sections.</small></span></span></li>
      <li><span><Volume2 size={18} /><span><strong>Sounds</strong><small>Interface sounds aren’t available yet.</small></span></span></li>
    </ul>}
    {tab === 'emulation' && <>
      <h2>Emulators</h2>
      <ul className="list settings">{emulators.filter(([name, , ready]) => !isNative() || name === 'mGBA' || name === 'melonDS' || ready).map(([name, runs, ready, line]) => <li key={name}>
        <span><Cpu size={18} /><span><strong>{name}</strong><small>{runs}</small></span></span>
        <span className={ready ? 'ready' : 'muted'}>{ready && <Check size={15} />} {line}</span>
        <button onClick={() => locate(name)}>Locate…</button>
      </li>)}
        <li><span><Cpu size={18} /><span><strong>Wii, N64 and more</strong><small>Not playable from Atlas yet.</small></span></span><span className="muted">Not available yet</span></li>
      </ul>
      {emulator.eden && <EdenSetup />}
    </>}
    {tab === 'appearance' && <ul className="list settings">
      <li><span><MonitorSmartphone size={18} /><span><strong>Appearance</strong></span></span>
        <span className="segmented" role="group" aria-label="Appearance">{(['system', 'light', 'dark'] as const).map(t =>
          <button key={t} aria-pressed={theme === t} onClick={() => setTheme(t)}>{t[0]!.toUpperCase() + t.slice(1)}</button>)}</span></li>
      <li><span><strong>Living scenery</strong><small>Drifting clouds and water on game artwork. Off when your system reduces motion.</small></span>
        <button aria-pressed={scenery} onClick={() => setScenery(!scenery)}>{scenery ? 'On' : 'Off'}</button></li>
      <li><span><PokeBall size={18} /><span><strong>Pokémon sprites</strong><small>{pack?.configured ? `Using ${pack.name}` : 'Choose a PokeAPI-style sprite folder on this computer.'}</small></span></span>
        <button onClick={choose}>Choose folder…</button></li>
    </ul>}
    {tab === 'about' && <ul className="list settings">
      <li><span><img className="about-mark" src="/atlas-logo.png" alt="" /><span><strong>Atlas</strong><small>Play. Collect. Transfer. Anywhere.</small></span></span></li>
      <li><span><strong>Built on</strong><small>PKForge and PKHeX (GPL-3.0-or-later). Data stays on this device.</small></span></li>
      <li><span><strong>Artwork</strong><small>Pokémon and game artwork © Nintendo, Creatures and GAME FREAK, for private non-commercial use.</small></span></li>
    </ul>}
  </>;
}
