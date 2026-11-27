import { useCallback, useEffect, useRef, useState } from 'react';
import { cancelImport, confirmUpdate, exportSave, prepareUpdate, request, type UpdatePreview, type Backup, type DepositPlan, type SaveContents, type State, type WithdrawPlan } from '../api';
import { Dialog, Pager, Sprite } from '../components';

type Review = { kind: 'deposit'; plan: DepositPlan } | { kind: 'withdraw'; plan: WithdrawPlan };
const text = (e: unknown) => (e instanceof Error ? e.message : String(e));

export function Transfer({ state, setState, initialSave, initialBank }: {
  state: State; setState: (s: State) => void; initialSave?: string; initialBank?: string;
}) {
  const [saveId, setSaveId] = useState(initialSave ?? state.saves[0]?.id ?? '');
  const [contents, setContents] = useState<SaveContents>();
  const [backups, setBackups] = useState<Backup[]>([]);
  const [saveBox, setSaveBox] = useState(0);
  const [bankBox, setBankBox] = useState(state.bank.entries.find(e => e.id === initialBank)?.box ?? 0);
  const [fromSave, setFromSave] = useState<number>();
  const [fromBank, setFromBank] = useState(initialBank);
  const [review, setReview] = useState<Review>();
  const [update, setUpdate] = useState<UpdatePreview>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const latest = useRef('');

  const run = async (task: () => Promise<void>) => {
    setBusy(true); setError('');
    try { await task(); } catch (e) { setError(text(e)); } finally { setBusy(false); }
  };
  const load = useCallback(async (id: string) => {
    latest.current = id;
    setContents(undefined); setBackups([]); setFromSave(undefined);
    if (!id) return;
    const [next, history] = await Promise.all([
      request<SaveContents>('read_save', { saveId: id }),
      request<Backup[]>('backups', { saveId: id }),
    ]);
    if (latest.current === id) { setContents(next); setBackups(history); }
  }, []);
  useEffect(() => { void run(() => load(saveId)); }, [saveId, load]);

  const box = contents?.boxes[saveBox];
  const chosenBank = state.bank.entries.find(e => e.id === fromBank);
  const planDeposit = (slot: number) => run(async () => {
    if (!contents || !box) return;
    setNotice('');
    setReview({ kind: 'deposit', plan: await request<DepositPlan>('preview_deposit', { saveId, box: box.index, slot, expectedHash: contents.hash }) });
  });
  const planWithdraw = (bankId: string, slot: number) => run(async () => {
    if (!contents || !box) return;
    setNotice('');
    setReview({ kind: 'withdraw', plan: await request<WithdrawPlan>('preview_withdraw', { bankId, saveId, box: box.index, slot, expectedHash: contents.hash }) });
  });
  const apply = () => run(async () => {
    if (!review) return;
    const { operationId, box, slot, expectedHash } = review.plan;
    const base = { operationId, saveId: review.plan.saveId, box, slot, expectedHash };
    // The exact reviewed request is kept, so a retry after a lost response repeats nothing.
    const next = review.kind === 'deposit'
      ? await request<State>('deposit', base)
      : await request<State>('withdraw', { ...base, bankId: review.plan.bankId });
    setState(next);
    setNotice(review.kind === 'deposit' ? 'Moved to the Bank.' : 'Moved into the save.');
    setReview(undefined); setFromBank(undefined);
    await load(saveId);
  });
  const closeReview = () => {
    setReview(undefined);
    // An unconfirmed apply may still have committed: reload before anything else.
    if (error) void run(async () => { setState(await request<State>('state')); await load(saveId); });
  };

  if (state.saves.length === 0) return <p className="empty muted">Add a save in Games before moving Pokémon.</p>;

  return <>
    {error && !review && !update && <p role="alert" className="error">{error}</p>}
    {notice && <p role="status" className="muted center">{notice}</p>}
    {contents?.readOnlyReason && <p className="error">{contents.readOnlyReason}</p>}
    <div className="columns">
      <section aria-label="Save box">
        <div className="toolbar">
          <select aria-label="Save" value={saveId} onChange={e => { setSaveId(e.target.value); setSaveBox(0); setNotice(''); }}>
            {state.saves.map(s => <option key={s.id} value={s.id}>{s.name} · {s.game}</option>)}
          </select>
        </div>
        <Pager title={box?.name ?? 'Reading…'} index={saveBox} count={contents?.boxes.length ?? 1} onChange={i => { setSaveBox(i); setFromSave(undefined); }} />
        <div className="grid">
          {Array.from({ length: box?.slotCount ?? 30 }, (_, slot) => {
            const p = box?.pokemon.find(x => x.slot === slot);
            // Dropping only stages a review; nothing moves until it is confirmed.
            return <button key={slot} className={fromSave === slot && p ? 'selected' : ''} disabled={busy || !contents || (!p && !fromBank)}
              aria-label={p ? `${p.speciesName}, save slot ${slot + 1}` : `Empty save slot ${slot + 1}`}
              draggable={!!p}
              onDragStart={e => e.dataTransfer.setData('text/atlas-save', String(slot))}
              onDragOver={e => { if (!p && e.dataTransfer.types.includes('text/atlas-bank')) e.preventDefault(); }}
              onDrop={e => { e.preventDefault(); const id = e.dataTransfer.getData('text/atlas-bank'); if (id && !p) void planWithdraw(id, slot); }}
              onClick={() => { if (p) { setFromSave(slot); setFromBank(undefined); } else void planWithdraw(fromBank!, slot); }}>
              {p && <><Sprite look={p} />{p.shiny && <span className="shiny">★</span>}</>}
            </button>;
          })}
        </div>
        <footer>
          <span>{fromBank ? `Choose an empty slot for ${chosenBank?.speciesName}.` : 'Select or drag a Pokémon.'}</span>
          <button className="primary" disabled={busy || fromSave === undefined} onClick={() => planDeposit(fromSave!)}>Move to Bank…</button>
        </footer>
        <div className="toolbar"><button className="quiet" disabled={busy || !contents} onClick={() => run(async () => {
          const save = state.saves.find(s => s.id === saveId)!;
          setNotice('');
          const extension = /\.[^.]+$/.exec(save.filename)?.[0] ?? '.sav';
          const done = await exportSave(saveId, `${save.name} (Atlas)${extension}`);
          if (done) setNotice(`Exported “${done.filename}”. Back up your game’s current save before replacing it.`);
        })}>Export save…</button>
          <button className="quiet" disabled={busy || !contents} onClick={() => run(async () => {
            setNotice('');
            setUpdate(await prepareUpdate(saveId) ?? undefined);
          })}>Update from file…</button></div>
        {backups.length > 0 && <details><summary>{backups.length} backup{backups.length === 1 ? '' : 's'}</summary>
          <ul>{backups.map(b => <li key={b.backupId}>{new Date(b.createdUtc).toLocaleString()} · {b.changeDescription}</li>)}</ul>
        </details>}
      </section>

      <section aria-label="Bank"
        onDragOver={e => { if (e.dataTransfer.types.includes('text/atlas-save')) e.preventDefault(); }}
        onDrop={e => { e.preventDefault(); const slot = e.dataTransfer.getData('text/atlas-save'); if (slot !== '') void planDeposit(Number(slot)); }}>
        <div className="toolbar"><strong>Atlas Bank</strong></div>
        <Pager title={`Bank ${bankBox + 1}`} index={bankBox} count={state.bank.boxCount} onChange={setBankBox} />
        <div className="grid">
          {Array.from({ length: 30 }, (_, slot) => {
            const e = state.bank.entries.find(x => x.box === bankBox && x.slot === slot);
            return <button key={slot} className={e && e.id === fromBank ? 'selected' : ''} disabled={busy || !e}
              aria-label={e ? `${e.speciesName}, Bank slot ${slot + 1}` : `Empty Bank slot ${slot + 1}`}
              draggable={!!e}
              onDragStart={ev => ev.dataTransfer.setData('text/atlas-bank', e!.id)}
              onClick={() => { setFromBank(e!.id); setFromSave(undefined); setNotice(''); }}>
              {e && <><Sprite look={e} />{e.shiny && <span className="shiny">★</span>}</>}
            </button>;
          })}
        </div>
        <footer><span>{chosenBank ? `${chosenBank.speciesName} · from ${chosenBank.sourceName}` : `${state.bank.entries.length} stored`}</span></footer>
      </section>
    </div>

    {update && <Dialog title="Update save" busy={busy} confirm="Replace" onClose={() => { void cancelImport(update.token); setUpdate(undefined); setError(''); }}
      onConfirm={() => run(async () => {
        setState(await confirmUpdate(update.token));
        setUpdate(undefined); setFromBank(undefined);
        setNotice('Save updated.');
        await load(saveId);
      })}>
      <p>Replace Atlas’s copy with “{update.filename}”. Boxed Pokémon: {update.boxedBefore} now, {update.boxedAfter} in the new file.</p>
      {update.missing.length > 0 && <p><strong>Not found in this file:</strong> {update.missing.join(', ')}. Atlas moved {update.missing.length === 1 ? 'it' : 'them'} into this save earlier. If you didn’t release or trade {update.missing.length === 1 ? 'it' : 'them'}, this may be the wrong file.</p>}
      <p className="muted">The current copy is backed up first. The file you chose is not changed.</p>
      {error && <p role="alert" className="error">{error}</p>}
    </Dialog>}

    {review && <Dialog title={review.kind === 'deposit' ? 'Move to Bank' : 'Move into save'} onClose={closeReview} busy={busy}
      confirm={error ? 'Retry' : 'Confirm'} onConfirm={apply}>
      <p>{review.plan.nickname && review.plan.nickname.toLowerCase() !== review.plan.speciesName.toLowerCase()
        ? `${review.plan.nickname} · ${review.plan.speciesName}` : review.plan.speciesName}</p>
      {review.kind === 'deposit' && review.plan.returning && <p>Atlas recognizes this Pokémon. Its history continues.</p>}
      {review.kind === 'withdraw' && <>
        {review.plan.backwards && <p><strong>Backward transfer.</strong> This is not an official route.</p>}
        <ul>{[...review.plan.changes, ...review.plan.warnings].map(line => <li key={line}>{line}</li>)}</ul>
        <p>Legality check: {review.plan.legality}</p>
      </>}
      <p className="muted">Atlas’s copy of the save is backed up first. Your original file is not changed.</p>
      {error && <p role="alert" className="error">{error} Success is not confirmed.</p>}
    </Dialog>}
  </>;
}
