import { Play } from 'lucide-react';
import type { LibraryGame } from '../api';
import { ConsoleField, emulatorFor, newGameStatus, runnable, type Emulators } from '../art';

/** A game file with no save yet: start a new adventure from it. */
export function NewGame({ rom, emulator, busy, start, importSave }: {
  rom: LibraryGame; emulator: Emulators; busy: boolean; start: () => void; importSave: () => void;
}) {
  const name = rom.game ?? rom.title;
  const runs = rom.game ? emulatorFor(rom.game, emulator) : 'Not a game Atlas recognises';
  const ready = rom.found && runnable(runs);
  return <div className="column">
    <ConsoleField game={name} label={name}>
      <h1>{name}</h1>
      <p>{rom.console}</p>
      <p className="state">{newGameStatus(rom, emulator)}</p>
      <div className="console-actions">
        <button className="play" disabled={busy || !ready} onClick={start}><Play size={15} fill="currentColor" /> Start New Game</button>
        <button className="secondary" disabled={busy} onClick={importSave}>Import a Save</button>
      </div>
    </ConsoleField>
    <dl className="facts">
      <dt>Game file</dt><dd>{rom.path.split(/[\\/]/).pop()}{rom.found ? '' : ' is missing'}</dd>
      <dt>Emulator</dt><dd>{runs}</dd>
      <dt>Saving</dt><dd>Save inside the game. When you quit, Atlas checks the save and asks before adding it.</dd>
    </dl>
  </div>;
}
