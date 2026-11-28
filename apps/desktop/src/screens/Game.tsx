import { ArrowLeftRight, Play } from 'lucide-react';
import { useState } from 'react';
import type { GameFile, Save } from '../api';
import { ConsoleField, emulatorFor, runnable, status, type Emulators } from '../art';
import { Dialog } from '../components';

export function Game({ save, file, emulator, busy, play, chooseFile, openBoxes, finish, discard }: {
  save: Save; file?: GameFile; emulator: Emulators; busy: boolean;
  play: () => void; chooseFile: () => void; openBoxes: () => void; finish: () => void; discard: () => void;
}) {
  const [discarding, setDiscarding] = useState(false);
  const runs = emulatorFor(save.game, emulator);
  const ready = runnable(runs) && !!file?.found && !save.session;
  const played = file?.lastPlayed ? new Date(file.lastPlayed) : null;
  return <div className="column">
    <ConsoleField game={save.game} label={save.game ?? 'Game'}>
      <h1>{save.game}</h1>
      <p>{[save.name, save.trainer?.trim() && `Trainer ${save.trainer.trim()}`].filter(Boolean).join(' · ')}</p>
      <p className="state" title={played?.toLocaleString()}>{status(save, file, emulator)}</p>
      <div className="console-actions">
        <button className="play" disabled={busy || !ready} onClick={play}><Play size={15} fill="currentColor" /> Play</button>
        <button className="secondary" onClick={openBoxes}><ArrowLeftRight size={15} /> Open Boxes</button>
      </div>
    </ConsoleField>

    {save.session && <section className="notice" role="status" aria-label="Open game session">
      <p>{save.session === 'refused'
        ? 'Atlas couldn’t accept the save from your last session. It is kept until you decide.'
        : 'A game session is still open for this save. Quit the emulator, then bring the save back.'}</p>
      <div className="console-actions">
        <button className="primary" disabled={busy} onClick={finish}>{save.session === 'refused' ? 'Try again' : 'Bring back save'}</button>
        <button disabled={busy} onClick={() => setDiscarding(true)}>Discard session…</button>
      </div>
    </section>}

    
    <dl className="facts">
      <dt>Game file</dt>
      <dd>{file?.file ? (file.found ? file.file : `${file.file} is missing`) : 'Not chosen'}</dd>
      <dd className="act"><button className="quiet" disabled={busy} onClick={chooseFile}>{file?.file ? 'Change…' : 'Choose file…'}</button></dd>
      <dt>Emulator</dt>
      <dd>{runnable(runs) ? `${runs}, fullscreen` : runs}</dd>
    </dl>

    {discarding && <Dialog title="Discard session" confirm="Discard" busy={busy} onClose={() => setDiscarding(false)}
      onConfirm={() => { setDiscarding(false); discard(); }}>
      <p>Atlas keeps its current save. Progress from that session won’t be applied; the played file is set aside in Atlas’s data, not deleted.</p>
    </Dialog>}
  </div>;
}
