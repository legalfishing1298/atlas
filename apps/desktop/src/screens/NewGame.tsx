import { ChevronLeft, Play } from 'lucide-react';
import type { LibraryGame } from '../api';
import { Cover } from '../art';
import { emulatorFor, newGameStatus, runnable, type Emulators } from '../games';
import { gameLine } from './Game';
import { Hero } from './Home';
import { JitNotice, JitTag } from './JitRequired';
import { WaitingSaves } from './WaitingSaves';

/** A game file with no save yet: start a new adventure from it. */
export function NewGame({ rom, emulator, busy, start, importSave, reviewWaiting, back }: {
  rom: LibraryGame; emulator: Emulators; busy: boolean; start: () => void; importSave: () => void;
  reviewWaiting: (id: string) => void; back: () => void;
}) {
  const name = rom.game ?? rom.title;
  const runs = rom.game ? emulatorFor(rom.game, emulator) : 'Not a game Atlas recognises';
  const ready = rom.found && runnable(runs);
  return <>
    <button className="link back" data-gamepad-back onClick={back}><ChevronLeft size={16} /> Games</button>
    <Hero game={name} label={name}>
      <h1>{name}</h1>
      <p>{gameLine(name) || rom.console} <JitTag game={name} /></p>
      <div className="actions">
        <button className="hero-main" disabled={busy || !ready} onClick={start}><Play size={15} fill="currentColor" /> Start New Game</button>
        <button className="hero-alt" disabled={busy} onClick={importSave}>Import a Save</button>
      </div>
    </Hero>
    <JitNotice game={name} />
    <div className="overview">
      <Cover game={name} />
      <div className="panel wide">
        <h3>A new adventure</h3>
        <dl className="facts">
          <div><dt>State</dt><dd>{newGameStatus(rom, emulator)}</dd></div>
          <div><dt>Game file</dt><dd>{rom.path.split(/[\\/]/).pop()}{rom.found ? '' : ' is missing'}</dd></div>
          <div><dt>Emulator</dt><dd>{runs}</dd></div>
          <div><dt>Saving</dt><dd>Save inside the game. When you quit, Atlas checks the save and asks before adding it.</dd></div>
        </dl>
      </div>
    </div>
    <WaitingSaves rom={rom} busy={busy} review={reviewWaiting} />
  </>;
}
