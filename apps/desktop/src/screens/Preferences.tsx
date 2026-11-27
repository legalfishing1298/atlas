import { useEffect, useState } from 'react';
import { chooseSpritePack, spritePackStatus, type SpritePack } from '../api';

export type Theme = 'system' | 'light' | 'dark';

export function Preferences({ theme, setTheme, spritesChanged }: { theme: Theme; setTheme: (t: Theme) => void; spritesChanged: () => void }) {
  const [pack, setPack] = useState<SpritePack>();
  const [error, setError] = useState('');
  useEffect(() => { void Promise.resolve(spritePackStatus()).then(setPack).catch(e => setError(String(e))); }, []);
  const choose = async () => {
    setError('');
    try {
      const next = await chooseSpritePack();
      if (next) { setPack(next); spritesChanged(); }
    } catch (e) { setError(String(e)); }
  };
  return <ul className="list settings">
    <li><span><strong>Appearance</strong></span>
      <span className="segmented" role="group" aria-label="Appearance">{(['system', 'light', 'dark'] as const).map(t =>
        <button key={t} aria-pressed={theme === t} onClick={() => setTheme(t)}>{t[0]!.toUpperCase() + t.slice(1)}</button>)}</span>
    </li>
    <li><span><strong>Pokémon sprites</strong><small>{pack?.configured ? pack.name : 'Atlas ships no Pokémon artwork. Choose a PokeAPI-style sprite folder on this computer.'}</small>
      {error && <small className="error" role="alert">{error}</small>}</span>
      <button onClick={choose}>Choose folder…</button></li>
    <li><span><strong>About Atlas</strong><small>Built on PKForge and PKHeX (GPL-3.0-or-later). Data stays on this device.</small></span></li>
  </ul>;
}
