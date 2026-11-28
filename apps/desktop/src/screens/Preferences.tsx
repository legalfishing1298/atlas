import { useEffect, useState } from 'react';
import { chooseSpritePack, isFullscreen, setFullscreen, spritePackStatus, type SpritePack } from '../api';

export type Theme = 'system' | 'light' | 'dark';

export function Preferences({ theme, setTheme, spritesChanged, emulator, melonPath, locate, openSetup }: {
  theme: Theme; setTheme: (t: Theme) => void; spritesChanged: () => void; emulator: { mgba: boolean; melonds: boolean };
  melonPath: string | null; locate: (name: 'mGBA' | 'melonDS') => void; openSetup: () => void;
}) {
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
  return <><h1 className="page-title">Settings</h1><ul className="list settings">
    <li><span><strong>Setup</strong><small>Get emulators ready and bring in games and saves from a folder.</small></span>
      <button className="primary" onClick={openSetup}>Go to setup</button></li>
    <li><span><strong>Fullscreen</strong><small>Recommended on Steam Deck and TVs.</small></span>
      <button aria-pressed={full} onClick={async () => { try { await setFullscreen(!full); setFull(!full); } catch (e) { setError(String(e)); } }}>{full ? 'On' : 'Off'}</button></li>
    <li><span><strong>Controller</strong><small>D-pad or stick to move, A to select, B to go back, L1 and R1 to switch tabs.</small></span></li>
    <li><span><strong>mGBA</strong><small>{emulator.mgba ? 'Installed. Runs Game Boy, Color and Advance games.' : 'Not installed. Install it to play Game Boy, Color and Advance games.'}</small></span>
      <button onClick={() => locate('mGBA')}>Locate…</button></li>
    <li><span><strong>melonDS</strong><small>{emulator.melonds ? `Experimental. Runs Nintendo DS games. Using ${melonPath ?? 'melonDS'}.` : 'Not found. Install it from melonds.kuribo64.net, open it once, then locate it here.'}</small></span>
      <button onClick={() => locate('melonDS')}>Locate…</button></li>
    <li><span><strong>Appearance</strong></span>
      <span className="segmented" role="group" aria-label="Appearance">{(['system', 'light', 'dark'] as const).map(t =>
        <button key={t} aria-pressed={theme === t} onClick={() => setTheme(t)}>{t[0]!.toUpperCase() + t.slice(1)}</button>)}</span>
    </li>
    <li><span><strong>Pokémon sprites</strong><small>{pack?.configured ? pack.name : 'Atlas ships no Pokémon artwork. Choose a PokeAPI-style sprite folder on this computer.'}</small>
      {error && <small className="error" role="alert">{error}</small>}</span>
      <button onClick={choose}>Choose folder…</button></li>
    <li><span><strong>About Atlas</strong><small>Built on PKForge and PKHeX (GPL-3.0-or-later). Data stays on this device.</small></span></li>
  </ul></>;
}
