import { ArrowLeftRight, ChevronLeft, Download, History, Play, RefreshCw, Sparkles } from 'lucide-react';
import { useEffect, useState } from 'react';
import { cancelImport, confirmUpdate, exportSave, prepareUpdate, request, type Backup, type GameFile, type LibraryGame, type RestorePreview, type Save, type State, type UpdatePreview } from '../api';
import { Cover } from '../art';
import { Dialog, Sprite, Tabs } from '../components';
import { CONSOLE_NAMES, consoleOf, emulatorFor, knownLook, runnable, status, type Emulators } from '../games';
import { Hero } from './Home';
import { Operations } from './Library';
import { JitNotice, JitTag } from './JitRequired';
import { WaitingSaves } from './WaitingSaves';

const ROMAN = ['', 'I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX'];
export const gameLine = (game: string | null | undefined) => {
  const look = knownLook(game);
  const machine = consoleOf(game);
  return [machine !== 'Other' && CONSOLE_NAMES[machine], look?.region, look && `Generation ${ROMAN[look.generation]}`].filter(Boolean).join(' · ');
};
type Tab = 'overview' | 'saves' | 'activity' | 'compatibility';
const TABS = [['overview', 'Overview'], ['saves', 'Saves'], ['activity', 'Activity'], ['compatibility', 'Compatibility']] as const;

type Catalog = { games: { id: string; name: string; capabilities: Record<string, { status: string; basis: string }> }[] };
const CAPABILITIES = [['identification', 'Recognised'], ['launch', 'Plays here'], ['import', 'Save import'], ['read', 'Box reading'],
  ['deposit', 'Deposit to Bank'], ['withdraw', 'Withdraw from Bank'], ['forwardTransfer', 'Forward transfer'], ['backwardTransfer', 'Backward transfer']] as const;

/** Atlas's own evidence for this game. It informs; the host still decides every move. */
function Compatibility({ game }: { game: string | null }) {
  const [catalog, setCatalog] = useState<Catalog | null>();
  useEffect(() => { void request<Catalog>('compatibility').then(setCatalog).catch(() => setCatalog(null)); }, []);
  const names = game?.split('/').map(n => n.trim()) ?? [];
  const entries = catalog?.games?.filter(g => names.includes(g.name)) ?? [];
  if (catalog === undefined) return <p className="muted">Reading…</p>;
  if (!entries.length) return <p className="muted">Atlas has no compatibility record for this game yet.</p>;
  return <>{entries.map(entry => <div key={entry.id} className="panel">
    <h3>{entry.name}</h3>
    <dl className="facts">{CAPABILITIES.map(([key, label]) => {
      const evidence = entry.capabilities[key];
      return evidence && <div key={key}><dt>{label}</dt><dd><span className={`evidence ${evidence.status}`}>{evidence.status === 'verified' ? 'Verified' : evidence.status === 'unsupported' ? 'Not supported' : 'Not verified yet'}</span>
        {evidence.status === 'verified' && <small>{evidence.basis}</small>}</dd></div>;
    })}</dl>
  </div>)}</>;
}

export function Game({ save, state, setState, file, rom, emulator, busy, play, chooseFile, openBoxes, finish, discard, startNew, reviewWaiting, openSave, back, notify }: {
  save: Save; state: State; setState: (s: State) => void; file?: GameFile; rom?: LibraryGame; emulator: Emulators; busy: boolean;
  play: () => void; chooseFile: () => void; openBoxes: () => void; finish: () => void; discard: () => void;
  startNew: (rom: LibraryGame) => void; reviewWaiting: (rom: LibraryGame, id: string) => void; openSave: (id: string) => void; back: () => void; notify: (text: string) => void;
}) {
  const [tab, setTab] = useState<Tab>('overview');
  const [discarding, setDiscarding] = useState(false);
  const [update, setUpdate] = useState<UpdatePreview>();
  const [backups, setBackups] = useState<Backup[]>();
  const [restoring, setRestoring] = useState<RestorePreview>();
  const [working, setWorking] = useState(false);
  const [error, setError] = useState('');
  const runs = emulatorFor(save.game, emulator);
  const ready = runnable(runs) && !!file?.found && !save.session;
  const played = file?.lastPlayed ? new Date(file.lastPlayed) : null;
  const locked = busy || working || !!save.session;
  const others = state.saves.filter(s => s.game === save.game && s.id !== save.id);
  const stored = state.bank.entries.filter(e => e.sourceName === save.name);

  const run = async (task: () => Promise<void>) => {
    setWorking(true); setError('');
    try { await task(); } catch (e) { setError(e instanceof Error ? e.message : String(e)); } finally { setWorking(false); }
  };
  const loadBackups = () => request<Backup[]>('backups', { saveId: save.id }).then(setBackups);
  useEffect(() => { if (tab === 'saves') void run(loadBackups); }, [tab, save.id]);

  return <>
    <button className="link back" data-gamepad-back onClick={back}><ChevronLeft size={16} /> Games</button>
    <Hero game={save.game} label={save.game ?? 'Game'}>
      <h1>{save.game}</h1>
      <p>{gameLine(save.game)} <JitTag game={save.game} /></p>
      <div className="actions">
        <button className="hero-main" disabled={busy || !ready} onClick={play}><Play size={15} fill="currentColor" /> Play</button>
        <button className="hero-alt" onClick={openBoxes}><ArrowLeftRight size={15} /> Open Boxes</button>
      </div>
    </Hero>
    <JitNotice game={save.game} />

    {save.session && <section className="notice" role="status" aria-label="Open game session">
      <p>{save.session === 'refused'
        ? 'Atlas couldn’t accept the save from your last session. It is kept until you decide.'
        : 'A game session is still open for this save. Quit the emulator, then bring the save back.'}</p>
      <div className="actions">
        <button className="primary" disabled={busy} onClick={finish}>{save.session === 'refused' ? 'Try again' : 'Bring back save'}</button>
        <button disabled={busy} onClick={() => setDiscarding(true)}>Discard session…</button>
      </div>
    </section>}

    <Tabs label="Game sections" tabs={TABS} value={tab} onChange={t => { setTab(t); setError(''); }} />
    {error && !update && !restoring && <p role="alert" className="error">{error}</p>}

    {tab === 'overview' && <div className="overview">
      <Cover game={save.game} />
      <div className="panel">
        <h3>This adventure</h3>
        <dl className="facts">
          <div><dt>Playthrough</dt><dd>{save.name}</dd></div>
          {save.trainer?.trim() && <div><dt>Trainer</dt><dd>{save.trainer.trim()}</dd></div>}
          <div><dt>State</dt><dd title={played?.toLocaleString()}>{status(save, file, emulator)}</dd></div>
          <div><dt>In your Bank</dt><dd>{stored.length ? <span className="mini-party">{stored.slice(0, 6).map(e => <span key={e.id} title={e.speciesName}><Sprite box look={e} /></span>)}{stored.length > 6 && <small>+{stored.length - 6}</small>}</span> : 'No Pokémon from this save'}</dd></div>
        </dl>
      </div>
      <div className="panel">
        <h3>Game info</h3>
        <dl className="facts">
          <div><dt>Game file</dt><dd>{file?.file ? (file.found ? file.file : `${file.file} is missing`) : 'Not chosen'}
            <button className="link" disabled={busy} onClick={chooseFile}>{file?.file ? 'Change…' : 'Choose file…'}</button></dd></div>
          <div><dt>Emulator</dt><dd>{runnable(runs) ? `${runs}, fullscreen` : runs}</dd></div>
          {rom && <div><dt>Revision</dt><dd>{rom.gameCode} · rev {rom.revision}</dd></div>}
        </dl>
      </div>
      {others.length > 0 && <div className="panel wide">
        <h3>Other playthroughs</h3>
        <ul className="list">{others.map(o => <li key={o.id}><span><strong>{o.name}</strong><small>{o.trainer?.trim() ? `Trainer ${o.trainer.trim()}` : ''}</small></span>
          <button onClick={() => openSave(o.id)}>Open</button></li>)}</ul>
      </div>}
    </div>}

    {tab === 'saves' && <>
      <ul className="list">
        <li><span><strong>Export save</strong><small>Writes a copy to a new file. Back up your game’s current save before replacing it.</small></span>
          <button disabled={locked} onClick={() => run(async () => {
            const extension = /\.[^.]+$/.exec(save.filename)?.[0] ?? '.sav';
            const done = await exportSave(save.id, `${save.name} (Atlas)${extension}`);
            if (done) notify(`Exported “${done.filename}”. Back up your game’s current save before replacing it.`);
          })}><Download size={15} /> Export save…</button></li>
        <li><span><strong>Update from a played file</strong><small>Replaces Atlas’s copy after you review the difference.</small></span>
          <button disabled={locked} onClick={() => run(async () => setUpdate(await prepareUpdate(save.id) ?? undefined))}><RefreshCw size={15} /> Update from file…</button></li>
        {rom && <li><span><strong>New playthrough</strong><small>Starts this game with no save. A save it writes is reviewed before it is added.</small></span>
          <button disabled={busy || !rom.found || !runnable(runs)} onClick={() => startNew(rom)}><Sparkles size={15} /> Start new…</button></li>}
      </ul>
      {rom && <WaitingSaves rom={rom} busy={busy} review={id => reviewWaiting(rom, id)} />}
      <section>
        <h2>Backups</h2>
        {!backups ? <p className="muted">Reading…</p> : backups.length === 0 ? <p className="muted">Atlas makes a backup before it changes this save.</p>
          : <ul className="list">{backups.map(b => <li key={b.backupId}><span><strong>{b.changeDescription ?? 'Backup'}</strong>
            <small><time dateTime={b.createdUtc}>{new Date(b.createdUtc).toLocaleString()}</time></small></span>
            <button disabled={locked} aria-label={`Restore backup from ${new Date(b.createdUtc).toLocaleString()}`}
              onClick={() => run(async () => setRestoring(await request<RestorePreview>('preview_restore', { saveId: save.id, backupId: b.backupId })))}><History size={15} /> Restore…</button></li>)}</ul>}
      </section>
    </>}

    {tab === 'activity' && (state.operations.some(o => o.saveName === save.name)
      ? <Operations operations={state.operations.filter(o => o.saveName === save.name)} />
      : <p className="muted">Nothing recorded for this save yet.</p>)}
    {tab === 'compatibility' && <Compatibility game={save.game} />}

    {update && <Dialog title="Update save" busy={working} confirm="Replace" onClose={() => { void cancelImport(update.token); setUpdate(undefined); setError(''); }}
      onConfirm={() => run(async () => {
        setState(await confirmUpdate(update.token));
        setUpdate(undefined);
        notify('Save updated.');
        await loadBackups();
      })}>
      <p>Replace Atlas’s copy with “{update.filename}”. Boxed Pokémon: {update.boxedBefore} now, {update.boxedAfter} in the new file.</p>
      {update.missing.length > 0 && <p><strong>Not found in this file:</strong> {update.missing.join(', ')}. Atlas moved {update.missing.length === 1 ? 'it' : 'them'} into this save earlier. If you didn’t release or trade {update.missing.length === 1 ? 'it' : 'them'}, this may be the wrong file.</p>}
      <p className="muted">The current copy is backed up first. The file you chose is not changed.</p>
      {error && <p role="alert" className="error">{error}</p>}
    </Dialog>}

    {restoring && <Dialog title="Restore backup" busy={working} confirm="Restore" onClose={() => { setRestoring(undefined); setError(''); }}
      onConfirm={() => run(async () => {
        setState(await request<State>('restore_backup', { saveId: save.id, backupId: restoring.backupId, expectedHash: restoring.expectedHash }));
        setRestoring(undefined);
        notify('Backup restored.');
        await loadBackups();
      })}>
      <p>Put Atlas’s copy back to how it was on {new Date(restoring.createdUtc).toLocaleString()}{restoring.changeDescription ? ` (${restoring.changeDescription.toLowerCase()})` : ''}. Boxed Pokémon: {restoring.boxedBefore} now, {restoring.boxedAfter} in the backup.</p>
      <p className="muted">Progress made after this backup is replaced. The current copy is backed up first, so this can be undone. Atlas checked that no Pokémon would end up in two places or be lost.</p>
      {error && <p role="alert" className="error">{error}</p>}
    </Dialog>}

    {discarding && <Dialog title="Discard session" confirm="Discard" busy={busy} onClose={() => setDiscarding(false)}
      onConfirm={() => { setDiscarding(false); discard(); }}>
      <p>Atlas keeps its current save. Progress from that session won’t be applied; the played file is set aside in Atlas’s data, not deleted.</p>
    </Dialog>}
  </>;
}
