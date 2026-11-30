import { Gift, Ticket } from 'lucide-react';
import { useCallback, useEffect, useState } from 'react';
import { request, type GameEvent, type SaveEvents, type State } from '../api';
import { Dialog, Loading } from '../components';
import { newOperationId } from '../release';

const text = (e: unknown) => (e instanceof Error ? e.message : String(e));

/**
 * Discontinued ticket events, reached by playing the game. The host decides what a save can take and writes only
 * after the player confirms; "activated" is shown only from what the host then reports.
 */
export function Events({ state, setState }: { state: State; setState: (s: State) => void }) {
  const [saveId, setSaveId] = useState(state.saves[0]?.id ?? '');
  const [data, setData] = useState<SaveEvents>();
  const [error, setError] = useState('');
  const [pending, setPending] = useState<{ event: GameEvent; operationId: string }>();
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState('');
  const save = state.saves.find(s => s.id === saveId);
  const load = useCallback(async (id: string) => {
    setError('');
    try { setData(await request<SaveEvents>('events', { saveId: id })); } catch (e) { setError(text(e)); }
  }, []);
  useEffect(() => { setData(undefined); if (saveId) void load(saveId); }, [saveId, load]);

  const activate = async () => {
    setBusy(true); setFailed('');
    try {
      // The same operation id on a retry: an activation that already committed is not repeated.
      setState(await request<State>('activate_event', { operationId: pending!.operationId, saveId, eventId: pending!.event.id, expectedHash: data!.hash }));
      setPending(undefined);
      await load(saveId);
    } catch (e) { setFailed(`${text(e)} The activation is not confirmed.`); } finally { setBusy(false); }
  };

  const shown = data?.saveId === saveId ? data : undefined;
  const card = (e: GameEvent) => <li key={e.id}>
    <h3><Ticket size={18} /> {e.title}</h3>
    <p>{e.unlocks}</p>
    <p className="muted">{e.history}</p>
    {e.prerequisite && <p className="muted">{e.prerequisite}</p>}
    <div className="actions">{e.refusal
      ? <p className="muted">{e.refusal}</p>
      : <button className="primary" aria-label={`Activate ${e.title}`} onClick={() => { setFailed(''); setPending({ event: e, operationId: newOperationId() }); }}>Activate…</button>}</div>
  </li>;
  const distributed = shown?.events.filter(e => e.distributed) ?? [];
  const unreleased = shown?.events.filter(e => !e.distributed) ?? [];

  return <>
    <h1 className="page-title">Event Center</h1>
    <section className="event-hero">
      <div><h2>Historical events</h2><p>Reopen ticket events that are no longer given out, then play them in your game. Atlas backs up your save and asks first.</p></div>
      <span className="gift"><Gift size={56} /></span>
    </section>
    {state.saves.length === 0 ? <p className="muted">Add a save to see which events its game had.</p> : <>
      <label className="event-pick">Save
        <select value={saveId} onChange={e => setSaveId(e.target.value)}>
          {state.saves.map(s => <option key={s.id} value={s.id}>{s.name}{s.game ? ` · ${s.game}` : ''}</option>)}
        </select>
      </label>
      {error && <p role="alert" className="error">{error} <button onClick={() => void load(saveId)}>Retry</button></p>}
      {!shown && !error && <Loading label="Checking this save…" />}
      {shown && shown.events.length === 0 && <p className="muted">Atlas has no ticket events for this game. Mystery Gift cards and other games are not supported yet.</p>}
      {distributed.length > 0 && <>
        <h2>Once distributed</h2>
        <ul className="event-list">{distributed.map(card)}</ul>
      </>}
      {unreleased.length > 0 && <>
        <h2>Never released</h2>
        <ul className="event-list">{unreleased.map(card)}</ul>
      </>}
      {shown && shown.history.length > 0 && <>
        <h2>Activated by Atlas</h2>
        <ul className="list">{shown.history.map(h => <li key={h.id}>
          <span>{h.title} · recreated by Atlas, not an original distribution</span>
          <time dateTime={h.at}>{new Date(h.at).toLocaleString()}</time>
        </li>)}</ul>
      </>}
    </>}
    {pending && save && <Dialog title={`Activate ${pending.event.title}`} busy={busy} confirm={failed ? 'Retry' : 'Activate'}
      onClose={() => { setPending(undefined); void load(saveId); }} onConfirm={() => void activate()}>
      <p>{pending.event.unlocks}</p>
      <p>Atlas backs up <strong>{save.name}</strong>, then {pending.event.needsItem ? `puts the ${pending.event.title} in its bag and switches the event on` : 'switches the event on'}. You can do this once, and Atlas cannot undo it here yet.</p>
      <p className="muted">This recreates the event; it is not an original distribution and does not make anything officially legitimate. It has not been checked by playing. The file you imported is not changed.</p>
      {failed && <p role="alert" className="error">{failed}</p>}
    </Dialog>}
  </>;
}
