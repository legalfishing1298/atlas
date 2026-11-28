import { useCallback, useEffect, useState } from 'react';
import {
  addScannedGames, finishSetup, locateEmulator, openDownloadPage, scanFolder, setupStatus,
  type FolderScan, type SetupStatus,
} from '../api';

const message = (e: unknown) => (e instanceof Error ? e.message : String(e));

/**
 * First-run setup, re-openable from Settings. Plain on purpose: design work is parked.
 * Emulators are found, never installed; games and saves are listed, and added only when the user confirms.
 */
export function Setup({ reviewSave, added, done }: {
  reviewSave: (id: string, name: string) => void; added: () => void; done: () => void;
}) {
  const [status, setStatus] = useState<SetupStatus>();
  const [scan, setScan] = useState<FolderScan>();
  const [picked, setPicked] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const run = async (task: () => Promise<void>) => {
    setBusy(true); setError(''); setNotice('');
    try { await task(); } catch (e) { setError(message(e)); } finally { setBusy(false); }
  };
  const refresh = useCallback(async () => setStatus(await setupStatus()), []);
  useEffect(() => { void run(refresh); }, [refresh]);

  const choose = () => run(async () => {
    const result = await scanFolder();
    if (!result) return;
    setScan(result);
    // Pokémon games not yet in the library start ticked; the user still confirms with Add.
    setPicked(result.games.filter(g => g.game && !g.inLibrary).map(g => g.id));
  });
  const addGames = () => run(async () => {
    const result = await addScannedGames(picked);
    if (result.errors.length) setError(result.errors.join(' '));
    if (result.added.length) setNotice(`Added ${result.added.map(g => g.title).join(', ')}.`);
    setScan(s => s && { ...s, games: s.games.map(g => picked.includes(g.id) && result.added.some(a => a.title === g.title) ? { ...g, inLibrary: true } : g) });
    setPicked([]);
    added();
  });

  return <div className="column setup">
    <h1 className="page-title">Set up Atlas</h1>
    <p className="muted">Get your emulators ready, then bring in games and saves. Nothing is installed or added without you.</p>
    {error && <p role="alert" className="error">{error}</p>}
    {notice && <p role="status" className="muted">{notice}</p>}

    <h2>1. Emulators</h2>
    <ul className="list settings">
      {status?.emulators.map(e => <li key={e.name}>
        <span><strong>{e.name}</strong>
          <small>{e.purpose}</small>
          <small>{e.available ? `Ready: ${e.path ?? e.name}.` : 'Not found.'} {e.isolation} {e.controller}</small>
          {!e.gameplayVerifiedOn.length && <small>Not yet tested in play on any platform.</small>}
          {!e.available && status.platform === 'linux' && <small>Install from Flathub: flatpak install flathub {e.flatpak}</small>}
          {!e.available && status.platform === 'macos' && <small>After installing, open it once from Finder and allow it in System Settings &gt; Privacy &amp; Security.</small>}
        </span>
        <span className="actions">
          {!e.available && <button disabled={busy} onClick={() => run(() => openDownloadPage(e.name))}>Download page</button>}
          <button disabled={busy} onClick={() => run(async () => { if (await locateEmulator(e.name)) await refresh(); })}>Locate…</button>
        </span>
      </li>)}
    </ul>
    {status?.steamDeck && <p className="muted">Steam Deck: install mGBA and melonDS from Discover (Flathub) in Desktop Mode. Atlas runs them through Flatpak and lets them see only the session folder. Not yet tested on a Deck.</p>}
    <button className="secondary" disabled={busy} onClick={() => run(refresh)}>Check again</button>

    <h2>2. Games and saves</h2>
    <p className="muted">Choose a folder. Atlas lists the game files and saves it finds there; saves are only read when you review them, and the originals are never changed.</p>
    <button disabled={busy} onClick={choose}>Choose folder…</button>
    {scan && <>
      <p className="muted">{scan.folder}{scan.truncated ? ' (large folder: some files were not looked at)' : ''}</p>
      <h3>Games ({scan.games.length})</h3>
      {scan.games.length ? <ul className="list settings">{scan.games.map(g => <li key={g.id}>
        <label><input type="checkbox" disabled={g.inLibrary} checked={g.inLibrary || picked.includes(g.id)}
          onChange={e => setPicked(p => e.target.checked ? [...p, g.id] : p.filter(id => id !== g.id))} />
          <span><strong>{g.game ?? g.title}</strong><small>{g.console} · {g.file}{g.inLibrary ? ' · already in your Library' : g.game ? '' : ' · not a game Atlas can play'}</small></span></label>
      </li>)}</ul> : <p className="muted">No game files found.</p>}
      {scan.games.length > 0 && <button disabled={busy || !picked.length} onClick={addGames}>Add {picked.length || ''} to Library</button>}
      <h3>Saves ({scan.saves.length})</h3>
      {scan.saves.length ? <ul className="list settings">{scan.saves.map(s => <li key={s.id}>
        <span><strong>{s.file}</strong><small>{Math.round(s.bytes / 1024)} KiB{s.besideGame ? ` · beside ${s.besideGame}` : ''}</small></span>
        <button disabled={busy} onClick={() => reviewSave(s.id, (s.besideGame ?? s.file.split(/[\\/]/).pop()!.replace(/\.[^.]+$/, '')).slice(0, 60))}>Review…</button>
      </li>)}</ul> : <p className="muted">No saves found.</p>}
      {scan.skipped.length > 0 && <details><summary>Skipped ({scan.skipped.length})</summary>
        <ul>{scan.skipped.map(s => <li key={s}><small>{s}</small></li>)}</ul></details>}
    </>}

    <h2>3. Done</h2>
    <button className="play" disabled={busy} onClick={() => run(async () => { await finishSetup(); done(); })}>Finish setup</button>
  </div>;
}
