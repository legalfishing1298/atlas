import { useEffect, useState } from 'react';
import { edenStatus, importEdenFirmware, importEdenKeys, isNative, openEden, type EdenStatus } from '../api';

/** What Atlas's own Eden still needs. The player chooses files from their own console; Atlas supplies none. */
export function EdenSetup() {
  const [status, setStatus] = useState<EdenStatus>();
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const refresh = () => Promise.resolve(edenStatus()).then(setStatus);
  useEffect(() => { void refresh().catch(e => setError(String(e))); }, []);
  const run = async (action: () => Promise<unknown>) => {
    setError(''); setBusy(true);
    try { await action(); await refresh(); } catch (e) { setError(String(e)); } finally { setBusy(false); }
  };
  return <section>
    <h2>Switch setup</h2>
    <p className="muted">{isNative()
      ? 'Switch games need keys and firmware from your own console, and JIT turned on with StikDebug each time you open Atlas. Atlas copies the files you choose into its Switch engine on this iPhone and never shares, syncs or downloads them.'
      : 'Eden needs keys and firmware from your own console. Atlas copies the files you choose into its own Eden folder on this computer and never shares, syncs or downloads them.'}</p>
    {error && <p className="error" role="alert">{error}</p>}
    <ul className="list settings">
      <li><span><strong>1. Keys</strong><small>{status?.keys ? 'Added' : 'Choose your prod.keys. A title.keys beside it comes too.'}</small></span>
        <button disabled={busy} onClick={() => run(importEdenKeys)}>Add keys…</button></li>
      <li><span><strong>2. Firmware</strong><small>{isNative()
        ? (status?.firmwareVersion ? `Version ${status.firmwareVersion}` : 'Choose the folder holding your .nca files, or a .zip of it.')
        : status?.firmware ? `Added (${status.firmware} files)` : 'Choose the folder holding your .nca files.'}</small></span>
        <button disabled={busy} onClick={() => run(importEdenFirmware)}>Add firmware…</button></li>
      {!isNative() && <li><span><strong>3. Open Eden once</strong><small>{status?.profile ? 'Done. Open it again to map a controller or install a game update.' : 'Eden makes its player profile; then quit it.'}</small></span>
        <button disabled={busy} onClick={() => run(openEden)}>Open Eden</button></li>}
    </ul>
  </section>;
}
