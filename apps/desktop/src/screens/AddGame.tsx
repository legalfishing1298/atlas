import { ChevronLeft, FolderOpen, Upload } from 'lucide-react';
import { Handheld } from '../art';
import type { Emulators } from '../games';
import { isNative } from '../api';

/** Register a game file. Files dropped anywhere on the window are read by the host, which checks their headers. */
export function AddGame({ emulator, busy, browse, importSave, openSetup, back }: {
  emulator: Emulators; busy: boolean; browse: () => void; importSave: () => void; openSetup: () => void; back: () => void;
}) {
  const consoles = [
    ['Game Boy & Color', '.gb .gbc', 'mGBA', emulator.mgba], ['Game Boy Advance', '.gba', 'mGBA', emulator.mgba], ['Nintendo DS', '.nds', 'melonDS', emulator.melonds],
    ['GameCube: Colosseum & XD', '.iso .gcm .rvz .wia', 'Dolphin', !!emulator.dolphin],
    ['Nintendo 3DS: X to Ultra Moon', '.3ds .cci .cxi, decrypted', 'Azahar', !!emulator.azahar],
    ['Nintendo Switch: Let’s Go to Z-A', '.nsp .xci, game name in the file name', 'Eden', !!emulator.eden],
  ] as const;
  // The iPhone app plays only what is built into it: mGBA, melonDS and, in device builds, Azahar and Dolphin.
  const offered = consoles.filter(c => !isNative() || c[2] === 'mGBA' || c[2] === 'melonDS' || ((c[2] === 'Azahar' || c[2] === 'Dolphin') && c[3]));
  return <>
    <button className="link back" data-gamepad-back onClick={back}><ChevronLeft size={16} /> Games</button>
    <h1 className="page-title">Add Game</h1>
    <div className="dropzone">
      <Handheld size={170} busy={busy} />
      <p>{busy ? 'Reading the game header…' : isNative() ? 'Choose a game file in Files' : 'Drop a game file here'}</p>
      <button className="primary big" disabled={busy} onClick={browse}><FolderOpen size={17} /> Browse Files</button>
      <small>{isNative()
        ? 'iPhone lets Atlas open only its own copy, so Atlas keeps one on this iPhone. Your original is not changed or shared.'
        : 'Atlas links to the file where it is. It never copies, changes or shares it.'}</small>
    </div>
    <section>
      <h2>What you can add</h2>
      <ul className="list">{offered.map(([name, formats, tool, ready]) => <li key={name}>
        <span><strong>{name}</strong><small>{formats} · played with {tool}{tool !== 'mGBA' ? ' (experimental)' : ''}</small></span>
        <span className={ready ? 'ready' : 'muted'}>{ready ? `${tool} ready` : isNative() ? 'Play not on iPhone yet' : `${tool} not installed`}</span>
      </li>)}</ul>
      <p className="muted">{isNative() ? 'Other consoles, disc images and archives aren’t supported yet.' : 'Other consoles, other 3DS and GameCube games and archives aren’t supported.'}</p>
    </section>
    <div className="actions">
      <button disabled={busy} onClick={importSave}><Upload size={15} /> Import a Save</button>
      {!isNative() && <button className="quiet" onClick={openSetup}>Scan a whole folder with Setup</button>}
    </div>
  </>;
}
