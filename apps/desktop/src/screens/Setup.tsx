import { ArrowLeft, ArrowRight, Check, Download, FolderSearch, Gamepad2, Laptop, MapPin, Monitor, Terminal } from 'lucide-react';
import { useCallback, useEffect, useState, type ReactNode } from 'react';
import {
  addScannedGames, downloadEmulator, emulatorDownloadPlan, finishSetup, locateEmulator, openDownloadPage, scanFolder, setupStatus,
  type DownloadPlan, type FolderScan, type SetupEmulator, type SetupStatus,
} from '../api';
import { Dialog } from '../components';

const message = (e: unknown) => (e instanceof Error ? e.message : String(e));
type Device = 'mac' | 'windows' | 'linux' | 'deck';
const DEVICES: [Device, string, ReactNode][] = [
  ['deck', 'Steam Deck', <Gamepad2 key="d" size={40} />], ['mac', 'Mac', <Laptop key="m" size={40} />],
  ['windows', 'Windows PC', <Monitor key="w" size={40} />], ['linux', 'Linux PC', <Terminal key="l" size={40} />],
];
const STEPS = ['Device', 'Emulators', 'Games and saves', 'Done'];

/** How to install an emulator on the chosen device. */
function installHint(device: Device, e: SetupEmulator) {
  if (e.downloadable === false) return 'Install it yourself, then use Locate….';
  if ((device === 'deck' || device === 'linux') && e.flatpak) return `Press Download: Atlas runs flatpak install --user flathub ${e.flatpak} (for your user, no password needed).`;
  if (device === 'mac') return 'Press Download, then open it once from Finder and allow it if macOS asks.';
  return 'Press Download and Atlas puts it in place.';
}

/**
 * First-run setup in steps, after EmuDeck: pick the device, get emulators ready, bring in games and saves.
 * Emulators install only when the user presses Download or Install all and confirms; games and saves are added only when the user confirms.
 */
export function Setup({ reviewSave, added, done }: {
  reviewSave: (id: string, name: string) => void; added: () => void; done: () => void;
}) {
  const [step, setStep] = useState(0);
  const [status, setStatus] = useState<SetupStatus>();
  const [device, setDevice] = useState<Device>();
  const [open, setOpen] = useState<string>();
  const [scan, setScan] = useState<FolderScan>();
  const [picked, setPicked] = useState<string[]>([]);
  const [addedTitles, setAddedTitles] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [plans, setPlans] = useState<DownloadPlan[]>([]);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const run = async (task: () => Promise<void>) => {
    setBusy(true); setError(''); setNotice('');
    try { await task(); } catch (e) { setError(message(e)); } finally { setBusy(false); }
  };
  const refresh = useCallback(async () => {
    const next = await setupStatus();
    setStatus(next);
    // The device Atlas detects is preselected; choosing another only changes the install guidance.
    setDevice(d => d ?? (next.steamDeck ? 'deck' : next.platform === 'macos' ? 'mac' : next.platform));
  }, []);
  useEffect(() => { void run(refresh); }, [refresh]);
  const detected: Device | undefined = status && (status.steamDeck ? 'deck' : status.platform === 'macos' ? 'mac' : status.platform);
  const label = DEVICES.find(d => d[0] === device)?.[1] ?? 'this device';

  const missing = status?.emulators.filter(e => !e.available && e.downloadable !== false) ?? [];
  // One failure does not stop the others; every result is reported.
  const planAll = (names: string[]) => run(async () => {
    const found: DownloadPlan[] = [], failed: string[] = [];
    for (const name of names) {
      try { found.push(await emulatorDownloadPlan(name)); } catch (e) { failed.push(`${name}: ${message(e)}`); }
    }
    setPlans(found);
    if (failed.length) setError(failed.join(' '));
  });
  const install = () => run(async () => {
    const done: string[] = [], failed: string[] = [];
    for (const p of plans) {
      setNotice(`Installing ${p.name}…`);
      try { done.push((await downloadEmulator(p.name)).message); } catch (e) { failed.push(`${p.name}: ${message(e)}`); }
    }
    setPlans([]);
    setNotice(done.join(' '));
    if (failed.length) setError(failed.join(' '));
    await refresh();
  });

  const choose = () => run(async () => {
    const result = await scanFolder();
    if (!result) return;
    setScan(result);
    // Pokémon games not yet in the library start ticked; nothing is added until the user presses Add.
    setPicked(result.games.filter(g => g.game && !g.inLibrary).map(g => g.id));
  });
  const addGames = () => run(async () => {
    const result = await addScannedGames(picked);
    if (result.errors.length) setError(result.errors.join(' '));
    const titles = result.added.map(g => g.title);
    if (titles.length) setNotice(`Added ${titles.join(', ')}.`);
    setAddedTitles(t => [...t, ...titles]);
    setScan(s => s && { ...s, games: s.games.map(g => picked.includes(g.id) && titles.includes(g.title) ? { ...g, inLibrary: true } : g) });
    setPicked([]);
    added();
  });

  const selected = status?.emulators.find(e => e.name === open);
  const ready = status?.emulators.filter(e => e.available).length ?? 0;

  return <div className="wizard">
    <ol className="steps" aria-label="Setup steps">{STEPS.map((s, i) =>
      <li key={s} aria-current={i === step ? 'step' : undefined} className={i < step ? 'past' : undefined}>{s}</li>)}</ol>
    {error && <p role="alert" className="error">{error}</p>}
    {!status && (busy
      ? <p role="status">Checking setup…</p>
      : <div><button onClick={() => run(refresh)}>Retry setup check</button></div>)}
    {notice && <p role="status" className="muted">{notice}</p>}

    {step === 0 && <section>
      <h1 className="wizard-title">Set up Atlas</h1>
      <p className="muted">Select your device. Atlas tailors the emulator instructions to it; nothing is downloaded until you ask.</p>
      <div className="tiles">{DEVICES.map(([id, name, icon]) =>
        <button key={id} className="tile" aria-pressed={device === id} onClick={() => setDevice(id)}>
          {device === id && <span className="tick" aria-hidden="true"><Check size={14} /></span>}
          {icon}<strong>{name}</strong>{detected === id && <small>This device</small>}
        </button>)}</div>
    </section>}

    {step === 1 && <section>
      <h1 className="wizard-title">Emulators for {label}</h1>
      <p className="muted">{ready} of {status?.emulators.length ?? 0} ready. Select one for details.</p>
      {missing.length > 0 && <div><button className="primary" disabled={busy} onClick={() => planAll(missing.map(e => e.name))}><Download size={15} /> Install all ({missing.length})</button></div>}
      <div className="tiles">{status?.emulators.map(e =>
        <button key={e.name} className="tile" aria-pressed={open === e.name} onClick={() => setOpen(open === e.name ? undefined : e.name)}>
          {e.available && <span className="tick" aria-label="Ready"><Check size={14} /></span>}
          <Gamepad2 size={36} /><strong>{e.name}</strong><small>{e.consoles.join(', ')}</small>
          <small className={e.available ? 'ok' : 'error'}>{e.available ? 'Ready' : 'Not found'}</small>
        </button>)}</div>
      {selected && <div className="detail">
        <h2>{selected.name}</h2>
        <p>{selected.purpose}</p>
        <p className="muted">{selected.available ? `Found at ${selected.path ?? selected.name}.` : installHint(device ?? 'mac', selected)}</p>
        <p className="muted">{selected.isolation} {selected.controller} Opens fullscreen.</p>
        {!selected.gameplayVerifiedOn.length && <p className="muted">Not yet tested in play on any platform.</p>}
        <div className="actions">
          {!selected.available && selected.downloadable !== false && <button className="primary" disabled={busy} onClick={() => planAll([selected.name])}><Download size={15} /> Download</button>}
          {!selected.available && selected.downloadUrl && <button className="quiet" disabled={busy} onClick={() => run(() => openDownloadPage(selected.name))}>Official site</button>}
          <button disabled={busy} onClick={() => run(async () => { if (await locateEmulator(selected.name)) await refresh(); })}><MapPin size={15} /> Locate…</button>
          <button className="quiet" disabled={busy} onClick={() => run(refresh)}>Check again</button>
        </div>
      </div>}
    </section>}

    {step === 2 && <section>
      <h1 className="wizard-title">Games and saves</h1>
      <p className="muted">Choose a folder. Atlas lists the game files and saves it finds; saves are only read when you review them, and the originals are never changed.</p>
      <div><button className="primary" disabled={busy} onClick={choose}><FolderSearch size={16} /> {scan ? 'Choose another folder…' : 'Choose folder…'}</button></div>
      {scan && <>
        <p className="muted">{scan.folder}{scan.truncated ? ' (large folder: some files were not looked at)' : ''}</p>
        <h2>Games ({scan.games.length})</h2>
        {scan.games.length ? <div className="tiles">{scan.games.map(g => {
          const on = g.inLibrary || picked.includes(g.id);
          return <button key={g.id} className="tile" aria-pressed={on} disabled={g.inLibrary}
            onClick={() => setPicked(p => on ? p.filter(id => id !== g.id) : [...p, g.id])}>
            {on && <span className="tick" aria-hidden="true"><Check size={14} /></span>}
            <strong>{g.game ?? g.title}</strong><small>{g.console}</small><small>{g.file}</small>
            {g.inLibrary ? <small>Already in your Library</small> : !g.game && <small>Not a game Atlas can play</small>}
          </button>;
        })}</div> : <p className="muted">No game files found.</p>}
        {scan.games.length > 0 && <div><button disabled={busy || !picked.length} onClick={addGames}>Add {picked.length || ''} to Library</button></div>}
        <h2>Saves ({scan.saves.length})</h2>
        {scan.saves.length ? <ul className="list">{scan.saves.map(s => <li key={s.id}>
          <span><strong>{s.file}</strong><small>{Math.round(s.bytes / 1024)} KiB{s.besideGame ? ` · beside ${s.besideGame}` : ''}</small></span>
          <button disabled={busy} onClick={() => reviewSave(s.id, (s.besideGame ?? s.file.split(/[\\/]/).pop()!.replace(/\.[^.]+$/, '')).slice(0, 60))}>Review…</button>
        </li>)}</ul> : <p className="muted">No saves found.</p>}
        {scan.skipped.length > 0 && <details><summary>Skipped ({scan.skipped.length})</summary>
          <ul>{scan.skipped.map(s => <li key={s}><small>{s}</small></li>)}</ul></details>}
      </>}
    </section>}

    {step === 3 && <section>
      <h1 className="wizard-title">You’re set</h1>
      <ul className="list">
        <li><span><strong>Emulators</strong><small>{status?.emulators.map(e => `${e.name}: ${e.available ? 'ready' : 'not found'}`).join(' · ')}</small></span></li>
        <li><span><strong>Games added</strong><small>{addedTitles.length ? addedTitles.join(', ') : 'None this time. Use Add Game in Library any time.'}</small></span></li>
        <li><span><strong>Later</strong><small>Settings › Go to setup brings you back here.</small></span></li>
      </ul>
    </section>}

    {plans.length > 0 && <Dialog title={plans.length === 1 ? `Download ${plans[0]!.name}` : `Install ${plans.length} emulators`} busy={busy}
      confirm={plans.length > 1 ? 'Install all' : plans[0]!.method === 'flatpak' ? 'Install' : 'Download'}
      onClose={() => setPlans([])} onConfirm={install}>
      {plans.map(plan => <div key={plan.name}>
        <p><strong>{plan.file}</strong>{plan.version ? ` (version ${plan.version})` : ''}</p>
        <p className="muted">From {plan.source}{plan.bytes ? ` · ${(plan.bytes / 1048576).toFixed(1)} MB` : ''}</p>
        {plan.destination && <p className="muted">{plan.installer ? 'Opens the official installer for you to finish.' : `Installs to ${plan.destination}. Nothing is overwritten.`}</p>}
        {plan.command && <p className="muted">Runs: {plan.command}</p>}
        <p className="muted">Checked by: {plan.check}.</p>
      </div>)}
      {busy && <p role="status">{notice || 'Downloading…'} This can take a few minutes.</p>}
    </Dialog>}

    <nav className="wizard-nav">
      {step > 0 && <button className="pill" disabled={busy} onClick={() => setStep(step - 1)}><ArrowLeft size={15} /> Back</button>}
      {step < 3
        ? <button className="pill primary" disabled={busy || !status} onClick={() => { setNotice(''); setError(''); setStep(step + 1); }}>Next <ArrowRight size={15} /></button>
        : <button className="pill primary" disabled={busy} onClick={() => run(async () => { await finishSetup(); done(); })}>Finish setup</button>}
    </nav>
  </div>;
}
