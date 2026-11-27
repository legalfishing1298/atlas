import { useEffect, useRef, useState } from 'react';
import { request, type Collection, type Save, type SaveDetail, type StoredPokemon, type WithdrawPreview } from '../api';

const message = (e: unknown) => (e instanceof Error ? e.message : String(e));

/** Choose a destination, review a nonmutating plan, then apply exactly that plan. */
export function WithdrawReview({ pokemon, saves, onDone, onClose }: {
  pokemon: StoredPokemon; saves: Save[];
  onDone: (collection: Collection) => void; onClose: () => void;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  const latest = useRef('');
  const [saveId, setSaveId] = useState('');
  const [detail, setDetail] = useState<SaveDetail>();
  const [boxIndex, setBoxIndex] = useState(0);
  const [slot, setSlot] = useState<number>();
  const [plan, setPlan] = useState<WithdrawPreview>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  useEffect(() => {
    const dialog = ref.current;
    dialog?.showModal();
    return () => dialog?.close();
  }, []);

  // Native records can pad an unset nickname with spaces.
  const name = pokemon.nickname.trim() || pokemon.speciesName;
  const review = detail?.review;
  const compatible = review?.format === pokemon.nativeFormat;
  const box = review?.boxes[boxIndex];
  const emptySlots = review
    ? Array.from({ length: review.slotsPerBox }, (_, i) => i).filter(i => !box?.pokemon.some(p => p.slot === i))
    : [];
  const chosenSlot = slot !== undefined && emptySlots.includes(slot) ? slot : emptySlots[0];

  async function chooseSave(id: string) {
    latest.current = id;
    setSaveId(id); setDetail(undefined); setBoxIndex(0); setSlot(undefined); setError('');
    if (!id) return;
    try {
      const value = await request<SaveDetail>('save_detail', { id });
      if (latest.current === id) setDetail(value);
    } catch (e) {
      if (latest.current === id) setError(message(e));
    }
  }
  async function preview() {
    if (!review || chosenSlot === undefined || busy) return;
    setBusy(true); setError('');
    try {
      setPlan(await request<WithdrawPreview>('preview_withdraw', {
        pokemonId: pokemon.id, saveId, targetBox: boxIndex, targetSlot: chosenSlot, expectedHash: review.hash,
      }));
    } catch (e) {
      setError(message(e));
    } finally {
      setBusy(false);
    }
  }
  async function apply() {
    if (!plan || busy) return;
    setBusy(true); setError('');
    try {
      const { operationId, pokemonId, saveId, targetBox, targetSlot, expectedHash } = plan;
      onDone(await request<Collection>('withdraw_pokemon', {
        operationId, pokemonId, saveId, targetBox, targetSlot, expectedHash,
      }));
    } catch (e) {
      setError(message(e));
      setBusy(false);
    }
  }

  return <dialog ref={ref} aria-labelledby="withdraw-review-title" onCancel={event => {
    event.preventDefault();
    if (!busy) onClose();
  }}>
    <h1 id="withdraw-review-title">{plan ? 'Review withdrawal' : `Return ${name} to a save`}</h1>
    {!plan && <>
      <p>Only managed Emerald copies are supported. Your original save file is not changed.</p>
      <label className="form-label">Managed save
        <select value={saveId} onChange={e => chooseSave(e.target.value)}>
          <option value="">Choose a save…</option>
          {saves.map(s => <option key={s.id} value={s.id}>{s.name}</option>)}
        </select>
      </label>
      {review && !compatible && <p role="status">This save cannot receive this Pokémon. Withdrawal between formats is not supported.</p>}
      {review && compatible && <>
        <label className="form-label">Box
          <select value={boxIndex} onChange={e => { setBoxIndex(Number(e.target.value)); setSlot(undefined); }}>
            {review.boxes.map((b, i) => <option key={b.index} value={i}>{b.name.trim() || `Box ${i + 1}`}</option>)}
          </select>
        </label>
        {emptySlots.length === 0 ? <p role="status">This box is full.</p> : <label className="form-label">Empty slot
          <select value={chosenSlot} onChange={e => setSlot(Number(e.target.value))}>
            {emptySlots.map(i => <option key={i} value={i}>Slot {i + 1}</option>)}
          </select>
        </label>}
      </>}
    </>}
    {plan && <>
      <p>{name === plan.pokemon.speciesName ? name : `${name} · ${plan.pokemon.speciesName}`}</p>
      <dl className="save-details">
        <dt>From</dt><dd>Atlas storage</dd>
        <dt>To</dt><dd>{plan.saveName} · Box {plan.targetBox + 1}, slot {plan.targetSlot + 1}</dd>
      </dl>
      <p>The preserved native record is written to the managed copy and leaves Atlas storage. Its Atlas identity and the pre-withdrawal save are retained.</p>
      <p>{plan.warning}</p>
      <details><summary>Verification details</summary>
        <dl><dt>Operation</dt><dd>{plan.operationId}</dd>
          <dt>Reviewed save hash</dt><dd className="hash">{plan.expectedHash}</dd>
          <dt>Prepared result hash</dt><dd className="hash">{plan.resultHash}</dd></dl>
      </details>
    </>}
    {error && <p role="alert" className="dialog-error">{error}{plan && ' No success has been confirmed. Retry checks this same operation; close to make a new plan.'}</p>}
    <div className="dialog-actions">
      <button disabled={busy} onClick={onClose}>{plan && error ? 'Close review' : 'Cancel'}</button>
      {plan
        ? <button className="primary" disabled={busy} onClick={apply}>{busy ? 'Applying…' : error ? 'Retry same withdrawal' : 'Apply withdrawal'}</button>
        : <button className="primary" disabled={busy || !compatible || chosenSlot === undefined} onClick={preview}>Review withdrawal</button>}
    </div>
  </dialog>;
}
