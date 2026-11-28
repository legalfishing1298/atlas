import { ArrowLeftRight, Play } from 'lucide-react';
import { useState } from 'react';
import type { GameFile, Save } from '../api';
import { Backdrop, GameIcon } from '../art';
import { Dialog } from '../components';

export function Game({ save, file, emulator, busy, play, chooseFile, openBoxes, finish, discard }: {
  save: Save; file?: GameFile; emulator: boolean; busy: boolean;
  play: () => void; chooseFile: () => void; openBoxes: () => void; finish: () => void; discard: () => void;
}) {
  const [discarding, setDiscarding] = useState(false);
  const ready = emulator && !!file?.found && !save.session;
  return <>
    <section className="hero" aria-label={save.game ?? 'Game'}>
      <Backdrop game={save.game} />
      <div className="hero-text">
        <GameIcon game={save.game} />
        <h1>{save.game}</h1>
        <p>{[save.name, save.trainer?.trim()].filter(Boolean).join(' · ')}</p>
        <div className="hero-actions">
          <button className="pill" disabled={busy || !ready} onClick={play}><Play size={16} fill="currentColor" /> Play</button>
          <button className="glass" onClick={openBoxes}><ArrowLeftRight size={15} /> Open Boxes</button>
        </div>
      </div>
    </section>

    {save.session && <section className="notice-card" aria-label="Open game session">
      <p>{save.session === 'refused'
        ? 'Atlas couldn’t accept the save from your last session. It is kept until you decide.'
        : 'A game session is still open for this save. Quit the emulator, then bring the save back.'}</p>
      <div className="hero-actions">
        <button className="primary" disabled={busy} onClick={finish}>{save.session === 'refused' ? 'Try again' : 'Bring back save'}</button>
        <button disabled={busy} onClick={() => setDiscarding(true)}>Discard session…</button>
      </div>
    </section>}

    <ul className="list">
      <li><span><strong>Game file</strong><small>{file?.file ? (file.found ? file.file : `${file.file} is missing`) : 'Choose your own copy of this game. Atlas never provides game files.'}</small></span>
        <button disabled={busy} onClick={chooseFile}>{file?.file ? 'Change…' : 'Choose file…'}</button></li>
      <li><span><strong>Emulator</strong><small>{emulator ? 'mGBA, fullscreen. Save in the game, then quit mGBA to return.' : 'mGBA is not installed.'}</small></span></li>
      <li><span><strong>Last played</strong><small>{file?.lastPlayed ? new Date(file.lastPlayed).toLocaleString() : 'Not yet'}</small></span></li>
    </ul>

    {discarding && <Dialog title="Discard session" confirm="Discard" busy={busy} onClose={() => setDiscarding(false)}
      onConfirm={() => { setDiscarding(false); discard(); }}>
      <p>Atlas keeps its current save. Progress from that session won’t be applied; the played file is set aside in Atlas’s data, not deleted.</p>
    </Dialog>}
  </>;
}
