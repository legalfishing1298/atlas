import { useEffect, useRef } from 'react';
import type { DepositPreview } from '../api';

/** Presentation only. The caller retains the exact reviewed request across retries. */
export function DepositReview({ preview, busy, error, onApply, onCancel }: {
  preview: DepositPreview; busy: boolean; error: string;
  onApply: () => void; onCancel: () => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    const dialog = ref.current;
    dialog?.showModal();
    return () => dialog?.close();
  }, []);
  return <dialog ref={ref} aria-labelledby="deposit-review-title" onCancel={event => {
    event.preventDefault();
    if (!busy) onCancel();
  }}>
    <h1 id="deposit-review-title">Review deposit</h1>
    <p>{preview.pokemon.nickname.trim() || preview.pokemon.speciesName} · {preview.pokemon.speciesName}</p>
    <dl className="save-details">
      <dt>Source</dt><dd>Managed save · Box {preview.sourceBox + 1}, slot {preview.sourceSlot + 1}</dd>
      <dt>Destination</dt><dd>{preview.boxName} · Slot {preview.slot + 1}</dd>
    </dl>
    <p>The selected record will be removed from the managed working copy and stored in Atlas. Its native bytes and the pre-deposit save are retained.</p>
    <p>{preview.warning}</p>
    <details><summary>Verification details</summary>
      <dl><dt>Operation</dt><dd>{preview.operationId}</dd>
        <dt>Reviewed save hash</dt><dd className="hash">{preview.expectedHash}</dd>
        <dt>Prepared result hash</dt><dd className="hash">{preview.resultHash}</dd></dl>
    </details>
    {error && <p role="alert" className="dialog-error">{error} No success has been confirmed. Retry checks this same operation; close and reload the save to make a new plan.</p>}
    <div className="dialog-actions">
      <button disabled={busy} onClick={onCancel}>{error ? 'Close review' : 'Cancel'}</button>
      <button className="primary" disabled={busy} onClick={onApply}>{busy ? 'Applying…' : error ? 'Retry same deposit' : 'Apply deposit'}</button>
    </div>
  </dialog>;
}
