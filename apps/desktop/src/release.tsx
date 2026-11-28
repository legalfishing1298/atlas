import { useEffect, useState } from 'react';
import { request, type BatchPlan, type State } from './api';
import { Dialog } from './components';

export type ReleaseTarget = { kind: 'bank'; bankId: string; place: string } | { kind: 'save'; saveId: string; box: number; slot: number; hash: string; place: string };
const text = (e: unknown) => (e instanceof Error ? e.message : String(e));
export const newOperationId = () => globalThis.crypto?.randomUUID?.() ?? `${Date.now().toString(16).padStart(8, '0')}-0000-4000-8000-${Math.random().toString(16).slice(2, 14).padEnd(12, '0')}`;

/**
 * Releasing moves a Pokémon to Atlas's Released list, from the Bank or from a save. A save release is checked by the
 * host first (the same review as a transfer) and written with a backup. Success is shown only after the host confirms.
 */
export function ReleaseDialog({ target, name, onClose, onDone }: { target: ReleaseTarget; name: string; onClose: () => void; onDone: (state: State) => void }) {
  const [plan, setPlan] = useState<BatchPlan>();
  const [operationId] = useState(newOperationId);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const move = target.kind === 'save' ? { kind: 'release' as const, box: target.box, slot: target.slot } : undefined;
  useEffect(() => {
    if (target.kind !== 'save') return;
    request<BatchPlan>('preview_batch', { saveId: target.saveId, expectedHash: target.hash, moves: [move] }).then(setPlan).catch(e => setError(text(e)));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);
  const refusal = plan?.items[0]?.refusal;
  const confirm = async () => {
    setBusy(true); setError('');
    try {
      // The same operation id on a retry: a release that already committed is not repeated.
      const state = target.kind === 'bank'
        ? await request<State>('release_bank', { operationId, bankIds: [target.bankId] })
        : await request<State>('apply_batch', { operationId: plan!.operationId, saveId: target.saveId, expectedHash: target.hash, moves: [move] });
      onDone(state);
    } catch (e) { setError(`${text(e)} The release is not confirmed.`); } finally { setBusy(false); }
  };
  return <Dialog title={`Release ${name}`} busy={busy} confirm={error ? 'Retry' : 'Release'} onClose={onClose}
    disabled={target.kind === 'save' && (!plan || !!refusal)} onConfirm={() => void confirm()}>
    <p>{name} leaves {target.place} and goes to <strong>Released</strong>. You can restore it from there until you empty Released.</p>
    {target.kind === 'save' && !plan && !error && <p className="muted">Checking…</p>}
    {refusal && <p className="error">Can’t release: {refusal}</p>}
    {target.kind === 'save' && plan && !refusal && <p className="muted">Atlas backs up this save first, then removes {name} from it. The file you imported is not changed.</p>}
    {error && <p role="alert" className="error">{error}</p>}
  </Dialog>;
}
