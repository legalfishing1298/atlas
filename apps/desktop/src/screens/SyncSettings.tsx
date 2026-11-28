import { useEffect, useState } from 'react';
import { Dialog } from '../components';
import { chooseSyncClient, connectSync, disconnectSync } from '../syncApi';
import { autoSync, changeSync, loadSync, runSync, setAutoSync, useSync } from '../syncStore';

type Confirm = { title: string; action: string; text: string; run: () => void };
/** A starting name, so signing in is one button; the user can change it. */
const suggestedName = () => (/Mac/.test(navigator.userAgent) ? 'My Mac' : /Windows/.test(navigator.userAgent) ? 'My PC' : 'My Linux device');
const when = (at: string | null) => (at ? new Date(at).toLocaleString() : 'never');

export function SyncSettings() {
  const { status, conflict, error, running } = useSync();
  const [name, setName] = useState<string>();
  const [confirm, setConfirm] = useState<Confirm>();
  useEffect(() => { void loadSync(); }, []);
  const connected = !!(status?.connected && status.signedIn);
  const deviceName = name ?? (status && status.deviceName !== 'This device' ? status.deviceName : suggestedName());

  return <>
    <p className="muted">Keeps your collection (saves, Bank, Released and notes) in an Atlas folder in your own Google Drive.
      Games, keys and firmware are never uploaded. New, and not yet checked with a real Google account.</p>
    {error && <p className="error" role="alert">{error}</p>}
    {status?.problem && <p className="error" role="alert">{status.problem}</p>}

    {status && !status.clientChosen && <ul className="list settings">
      <li><span><strong>1. Your Google client file</strong>
        <small>Create a “Desktop app” OAuth client in your own Google Cloud project and download its file. Steps are in docs/SYNC.md.</small></span>
        <button className="primary" disabled={running} onClick={() => void changeSync(chooseSyncClient)}>Choose client file…</button></li>
    </ul>}

    {status?.clientChosen && !connected && <ul className="list settings">
      <li><span><strong>This device’s name</strong><small>Shown on your other devices.</small></span>
        <input aria-label="This device’s name" value={deviceName} maxLength={30} onChange={e => setName(e.target.value)} placeholder="Living room PC" /></li>
      <li><span><strong>Sign in</strong><small>Opens your browser. Atlas can only see files it created.</small></span>
        <button className="primary" disabled={running || !deviceName.trim()} onClick={() => void changeSync(() => connectSync(deviceName.trim())).then(() => runSync())}>
          {running ? 'Waiting for Google…' : 'Sign in with Google'}</button></li>
      {!status.builtInClient && <li><span><strong>Client file</strong><small>Use the same file on every device.</small></span>
        <button disabled={running} onClick={() => void changeSync(chooseSyncClient)}>Choose another…</button></li>}
      {status.connected && <li><span><strong>Stop syncing this device</strong><small>Makes it writable again without signing in.</small></span>
        <button disabled={running} onClick={() => void changeSync(disconnectSync)}>Disconnect</button></li>}
    </ul>}

    {connected && status && <>
      {conflict && <section role="alert">
        <h2>Choose which collection to keep</h2>
        <p>{conflict.reason} Atlas never merges them, so no Pokémon can end up in two places.</p>
        <ul className="list settings">
          <li><span><strong>This device</strong><small>Uploads it and makes this the main device. Drive’s versions are kept in Drive.</small></span>
            <button disabled={running} onClick={() => setConfirm({
              title: 'Keep this device’s collection?', action: 'Keep this device',
              text: 'Your other devices will receive this collection. What is only in Drive’s version will not be in it.',
              run: () => void runSync({ resolve: 'local' }),
            })}>Keep this device</button></li>
          {conflict.versions.map(version => <li key={version.id}>
            <span><strong>Drive, {when(version.createdAt)}</strong><small>Main device: {version.writerName}</small></span>
            <button disabled={running} onClick={() => setConfirm({
              title: 'Replace this device’s collection?', action: 'Use Drive’s version',
              text: 'This device’s collection is backed up on this device, then replaced. Atlas cannot restore that backup from the app yet.',
              run: () => void runSync({ resolve: version.id }),
            })}>Use this</button>
          </li>)}
        </ul>
      </section>}
      <ul className="list settings">
        <li><span><strong>Last synced {when(status.lastSyncedAt)}</strong>
          <small>{status.localChanges ? 'This device has changes not yet in Drive.' : 'No changes waiting on this device.'}</small></span>
          <button className="primary" disabled={running} onClick={() => void runSync()}>{running ? 'Syncing…' : 'Sync now'}</button></li>
        <li><span><strong>Automatic sync</strong><small>On opening Atlas, after changes and every few minutes while it is open.</small></span>
          <button aria-pressed={autoSync()} onClick={() => setAutoSync(!autoSync())}>{autoSync() ? 'On' : 'Off'}</button></li>
        <li><span><strong>{status.mainDevice ? 'This is the main device' : status.readOnly ? `Main device: ${status.mainDeviceName}` : 'Main device not set yet'}</strong>
          <small>Only the main device can import, play, move or release. Others follow it.</small></span>
          {status.readOnly && <button disabled={running} onClick={() => setConfirm({
            title: 'Make this the main device?', action: 'Make main device',
            text: `Sync “${status.mainDeviceName}” first. Anything changed there and not yet synced will need you to choose between the two.`,
            run: () => void runSync({ claim: true }),
          })}>Make this the main device</button>}</li>
        <li><span><strong>Disconnect {status.deviceName}</strong><small>Signs out. Your collection stays here and in Drive.</small></span>
          <button disabled={running} onClick={() => setConfirm({
            title: 'Disconnect sync?', action: 'Disconnect',
            text: 'This device becomes writable on its own. If it changes and you reconnect, you will have to choose between it and Drive.',
            run: () => void changeSync(disconnectSync),
          })}>Disconnect</button></li>
      </ul>
    </>}

    {confirm && <Dialog title={confirm.title} confirm={confirm.action} busy={false} onClose={() => setConfirm(undefined)}
      onConfirm={() => { confirm.run(); setConfirm(undefined); }}>
      <p>{confirm.text}</p>
    </Dialog>}
  </>;
}
