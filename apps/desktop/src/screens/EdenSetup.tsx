import { useEffect, useState } from 'react';
import { edenStatus, importEdenFirmware, importEdenKeys, isNative, openEden, type EdenStatus } from '../api';

/** What Atlas's own Eden still needs. The player chooses files from their own console; Atlas supplies none. */
export function EdenSetup() {
  const [status, setStatus] = useState<EdenStatus>();
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [working, setWorking] = useState('');
  const [notice, setNotice] = useState('');
  const refresh = () => Promise.resolve(edenStatus()).then(setStatus);
  useEffect(() => { void refresh().catch(e => setError(String(e))); }, []);
  // Each step says when it starts and when it is done: firmware takes a minute and the picker gives no sign of it.
  const run = async (action: () => Promise<unknown>, doing = '', done?: (s?: EdenStatus) => string) => {
    setError(''); setNotice(''); setBusy(true); setWorking(doing);
    try {
      const result = await action();
      const next = await edenStatus();
      setStatus(next);
      if (result !== false && result !== null && done) setNotice(done(next));
    } catch (e) { setError(String(e)); } finally { setBusy(false); setWorking(''); }
  };
  const firmware = (zip: boolean) => run(() => importEdenFirmware(zip), 'Installing firmware… this can take a minute.',
    s => s?.firmwareVersion ? `Firmware ${s.firmwareVersion} installed.` : 'Firmware installed.');
  return <section>
    <h2>Switch setup</h2>
    <p className="muted">{isNative()
      ? 'Switch games need keys and firmware from your own console, and JIT turned on with StikDebug each time you open Atlas. Atlas copies the files you choose into its Switch engine on this iPhone and never shares, syncs or downloads them.'
      : 'Eden needs keys and firmware from your own console. Atlas copies the files you choose into its own Eden folder on this computer and never shares, syncs or downloads them.'}</p>
    {error && <p className="error" role="alert">{error}</p>}
    {working && <p role="status">{working}</p>}
    {notice && <p role="status" className="ok">{notice}</p>}
    <ul className="list settings">
      <li><span><strong>1. Keys</strong><small>{status?.keys ? 'Added' : 'Choose your prod.keys. A title.keys beside it comes too.'}</small></span>
        <button disabled={busy} onClick={() => run(importEdenKeys, 'Adding keys…', () => 'Keys added.')}>Add keys…</button></li>
      <li><span><strong>2. Firmware</strong><small>{isNative()
        ? (status?.firmwareVersion ? `Version ${status.firmwareVersion}` : 'Choose the folder holding your .nca files, or a .zip of it.')
        : status?.firmware ? `Added (${status.firmware} files)` : 'Choose the folder holding your .nca files, or a .zip of it.'}</small></span>
        <span className="actions"><button disabled={busy} onClick={() => firmware(false)}>Add firmware…</button>
          {!isNative() && <button disabled={busy} onClick={() => firmware(true)}>From .zip…</button>}</span></li>
      {!isNative() && <li><span><strong>3. Open Eden once</strong><small>{status?.profile ? 'Done. Open it again to map a controller or install a game update.' : 'Eden makes its player profile; then quit it.'}</small></span>
        <button disabled={busy} onClick={() => run(openEden)}>Open Eden</button></li>}
    </ul>
    {status?.appleSilicon && <p className="muted"><strong>If a game crashes on this Mac:</strong> press Open Eden, and in its settings under System turn off Multicore CPU Emulation. Eden v0.2.1 can crash with it on. Games may run slower with it off.</p>}
  </section>;
}
