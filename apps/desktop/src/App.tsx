import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react';
import {
  cancelImport, confirmImport, prepareImport, request,
  type Backup, type DepositPlan, type ImportPreview, type SaveContents, type State, type WithdrawPlan,
} from './api';

const text = (e: unknown) => (e instanceof Error ? e.message : String(e));
type Review = { kind: 'deposit'; plan: DepositPlan } | { kind: 'withdraw'; plan: WithdrawPlan };

export function App() {
  const [state, setState] = useState<State>();
  const [saveId, setSaveId] = useState('');
  const [contents, setContents] = useState<SaveContents>();
  const [backups, setBackups] = useState<Backup[]>([]);
  const [saveBox, setSaveBox] = useState(0);
  const [bankBox, setBankBox] = useState(0);
  const [fromSave, setFromSave] = useState<number>();
  const [fromBank, setFromBank] = useState<string>();
  const [review, setReview] = useState<Review>();
  const [importing, setImporting] = useState<ImportPreview>();
  const [name, setName] = useState('');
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

  useEffect(() => {
    void run(async () => {
      const next = await request<State>('state');
      setState(next);
      const first = next.saves[0]?.id ?? '';
      setSaveId(first);
      await load(first);
    });
  }, [load]);

  const choose = (id: string) => { setSaveId(id); setSaveBox(0); setNotice(''); void run(() => load(id)); };
  const box = contents?.boxes[saveBox];
  const bankAt = (slot: number) => state?.bank.entries.find(e => e.box === bankBox && e.slot === slot);
  const chosenBank = state?.bank.entries.find(e => e.id === fromBank);

  const planDeposit = () => run(async () => {
    if (!contents || !box || fromSave === undefined) return;
    setReview({ kind: 'deposit', plan: await request<DepositPlan>('preview_deposit', { saveId, box: box.index, slot: fromSave, expectedHash: contents.hash }) });
  });
  const planWithdraw = (slot: number) => run(async () => {
    if (!contents || !box || !fromBank) return;
    setReview({ kind: 'withdraw', plan: await request<WithdrawPlan>('preview_withdraw', { bankId: fromBank, saveId, box: box.index, slot, expectedHash: contents.hash }) });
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

  return <main>
    <header>
      <h1><img src="/atlas-logo.png" alt="" />Atlas</h1>
      <div className="controls">
        {state && state.saves.length > 0 && <select aria-label="Save" value={saveId} onChange={e => choose(e.target.value)}>
          {state.saves.map(s => <option key={s.id} value={s.id}>{s.name} · {s.game}</option>)}
        </select>}
        <button disabled={busy} onClick={() => run(async () => {
          const preview = await prepareImport();
          if (preview) { setImporting(preview); setName(preview.filename.replace(/\.[^.]+$/, '').slice(0, 60)); }
        })}>Import save…</button>
      </div>
    </header>

    {state?.needsAttention && <p role="alert" className="error">An interrupted transfer needs attention. Transfers are paused.</p>}
    {error && !review && !importing && <p role="alert" className="error">{error}</p>}
    {notice && <p role="status" className="notice">{notice}</p>}
    {contents?.readOnlyReason && <p className="error">{contents.readOnlyReason}</p>}

    {state && state.saves.length === 0 && <section className="empty">
      <h2>Add your first save</h2>
      <p>Atlas works on its own copy. Your original file is never changed.</p>
    </section>}

    {state && state.saves.length > 0 && <div className="columns">
      <section aria-label="Save box">
        <Pager title={box?.name ?? 'Reading…'} index={saveBox} count={contents?.boxes.length ?? 1} onChange={i => { setSaveBox(i); setFromSave(undefined); }} />
        <div className="grid">
          {Array.from({ length: box?.slotCount ?? 30 }, (_, slot) => {
            const p = box?.pokemon.find(x => x.slot === slot);
            return <button key={slot} className={fromSave === slot && p ? 'selected' : ''} disabled={busy || !contents || (!p && !fromBank)}
              aria-label={p ? `${p.speciesName}, save slot ${slot + 1}` : `Empty save slot ${slot + 1}`}
              onClick={() => { if (p) { setFromSave(slot); setFromBank(undefined); } else void planWithdraw(slot); }}>
              {p && <><span>{p.shiny ? '★ ' : ''}{p.speciesName}</span><small>Lv. {p.level}</small></>}
            </button>;
          })}
        </div>
        <footer>
          <span>{fromBank ? `Choose an empty slot for ${chosenBank?.speciesName}.` : 'Select a Pokémon to move it.'}</span>
          <button className="primary" disabled={busy || fromSave === undefined} onClick={planDeposit}>Move to Bank…</button>
        </footer>
        {backups.length > 0 && <details><summary>{backups.length} backup{backups.length === 1 ? '' : 's'}</summary>
          <ul>{backups.map(b => <li key={b.backupId}>{new Date(b.createdUtc).toLocaleString()} · {b.changeDescription}</li>)}</ul>
        </details>}
      </section>

      <section aria-label="Bank">
        <Pager title={`Bank ${bankBox + 1}`} index={bankBox} count={state.bank.boxCount} onChange={setBankBox} />
        <div className="grid">
          {Array.from({ length: 30 }, (_, slot) => {
            const e = bankAt(slot);
            return <button key={slot} className={e && e.id === fromBank ? 'selected' : ''} disabled={busy || !e}
              aria-label={e ? `${e.speciesName}, Bank slot ${slot + 1}` : `Empty Bank slot ${slot + 1}`}
              onClick={() => { setFromBank(e!.id); setFromSave(undefined); setNotice(''); }}>
              {e && <><span>{e.shiny ? '★ ' : ''}{e.speciesName}</span><small>Lv. {e.level}</small></>}
            </button>;
          })}
        </div>
        <footer><span>{chosenBank ? `From ${chosenBank.sourceName} · Gen ${chosenBank.generation}` : `${state.bank.entries.length} stored`}</span></footer>
      </section>
    </div>}

    {review && <Dialog title={review.kind === 'deposit' ? 'Move to Bank' : 'Move into save'} onClose={closeReview} busy={busy}
      confirm={error ? 'Retry' : 'Confirm'} onConfirm={apply}>
      <p>{review.plan.nickname && review.plan.nickname.toLowerCase() !== review.plan.speciesName.toLowerCase()
        ? `${review.plan.nickname} · ${review.plan.speciesName}` : review.plan.speciesName}</p>
      {review.kind === 'withdraw' && <>
        {review.plan.backwards && <p><strong>Backward transfer.</strong> This is not an official route.</p>}
        <ul>{[...review.plan.changes, ...review.plan.warnings].map(line => <li key={line}>{line}</li>)}</ul>
        <p>Legality check: {review.plan.legality}</p>
      </>}
      <p className="muted">Atlas's copy of the save is backed up first. Your original file is not changed.</p>
      {error && <p role="alert" className="error">{error} Success is not confirmed.</p>}
    </Dialog>}

    {importing && <Dialog title="Import save" busy={busy} confirm="Import" disabled={importing.duplicate || !name.trim()}
      onClose={() => { void cancelImport(importing.token); setImporting(undefined); setError(''); }}
      onConfirm={() => run(async () => {
        const next = await confirmImport(importing.token, name);
        setState(next); setImporting(undefined);
        const added = next.saves[next.saves.length - 1]!.id;
        setSaveId(added); setSaveBox(0);
        await load(added);
      })}>
      <p>{importing.review.gameName} · Trainer {importing.review.trainer}</p>
      {importing.duplicate && <p>This save is already in Atlas.</p>}
      <label>Name<input value={name} maxLength={60} onChange={e => setName(e.target.value)} /></label>
      {error && <p role="alert" className="error">{error}</p>}
    </Dialog>}
  </main>;
}

function Pager({ title, index, count, onChange }: { title: string; index: number; count: number; onChange: (i: number) => void }) {
  return <div className="pager">
    <button aria-label={`Previous box before ${title}`} disabled={count < 2} onClick={() => onChange((index + count - 1) % count)}>‹</button>
    <h2>{title}</h2>
    <button aria-label={`Next box after ${title}`} disabled={count < 2} onClick={() => onChange((index + 1) % count)}>›</button>
  </div>;
}

function Dialog({ title, children, confirm, busy, disabled, onConfirm, onClose }: {
  title: string; children: ReactNode; confirm: string; busy: boolean; disabled?: boolean; onConfirm: () => void; onClose: () => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => { const d = ref.current; d?.showModal(); return () => d?.close(); }, []);
  return <dialog ref={ref} aria-label={title} onCancel={e => { e.preventDefault(); if (!busy) onClose(); }}>
    <h2>{title}</h2>
    {children}
    <div className="actions">
      <button disabled={busy} onClick={onClose}>Cancel</button>
      <button className="primary" disabled={busy || disabled} onClick={onConfirm}>{busy ? 'Working…' : confirm}</button>
    </div>
  </dialog>;
}
