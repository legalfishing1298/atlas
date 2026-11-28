import { useCallback, useEffect, useRef, useState } from 'react';
import { cancelImport, confirmUpdate, exportSave, prepareUpdate, request, type Backup, type BankFacts, type BatchItem, type BatchPlan, type Move, type Pokemon, type SaveContents, type State, type UpdatePreview } from '../api';
import { ArrowLeftRight } from 'lucide-react';
import { Cover, PokeBall } from '../art';
import { Dialog, Loading, Pager, Shiny, Sprite, Types } from '../components';
import { genderMark } from '../games';
import { BallIcon, ItemIcon, OriginMark, RibbonStrip } from '../pokesprite';
import { displayName } from './Collection';
import { ReleaseDialog, type ReleaseTarget } from '../release';
import { useSlotDrag } from '../drag';

type Look = { species: number; form: number; shiny: boolean; gender: number; speciesName: string };
type Staged = { move: Move; look: Look };
const plural = (n: number) => `${n} move${n === 1 ? '' : 's'}`;
const text = (e: unknown) => (e instanceof Error ? e.message : String(e));

/** What the selected Pokémon is and, from the host's own dry run, what moving it would do. */
function Summary({ facts, where, check, openProfile, release }: { facts?: Pokemon; where: string; check?: { item?: BatchItem; error?: string; note?: string }; openProfile: (id: string) => void; release?: () => void }) {
  if (!facts) return <aside className="inspector summary" aria-label="Selected Pokémon"><Loading label="Reading…" /></aside>;
  const name = displayName(facts);
  const met = [facts.metLocation, facts.metLevel ? `Lv. ${facts.metLevel}` : '', facts.metDate].filter(Boolean).join(' · ');
  const awards = [facts.ribbons ? `${facts.ribbons} ribbon${facts.ribbons === 1 ? '' : 's'}` : '', facts.marks ? `${facts.marks} mark${facts.marks === 1 ? '' : 's'}` : ''].filter(Boolean).join(', ');
  const item = check?.item;
  return <aside className="inspector summary" aria-label="Selected Pokémon">
    <div className="portrait"><span className="hop" key={`${facts.species}-${where}-${facts.slot}`}><Sprite look={facts} /></span></div>
    <div>
      <h2>{name} <span className="muted">{genderMark(facts.gender)}</span>{facts.shiny && <Shiny />}</h2>
      <p className="muted">{[name !== facts.speciesName && facts.speciesName, `Lv. ${facts.level}`].filter(Boolean).join(' · ')}</p>
      {facts.types && facts.types.length > 0 && <p className="type-row"><Types types={facts.types} /></p>}
      <dl>
        <dt>In</dt><dd>{where}</dd>
        {facts.nature && <><dt>Nature</dt><dd>{facts.nature}</dd></>}
        {facts.ability && <><dt>Ability</dt><dd>{facts.ability}</dd></>}
        <dt>Held item</dt><dd className="with-icon"><ItemIcon id={facts.heldItemId} name={facts.item} />{facts.item || 'None'}</dd>
        {facts.ball && <><dt>Poké Ball</dt><dd className="with-icon"><BallIcon id={facts.ballId} name={facts.ball} />{facts.ball}</dd></>}
        <dt>Original Trainer</dt><dd>{facts.originalTrainer || 'Unknown'}</dd>
        {facts.originGame && <><dt>Origin game</dt><dd>{facts.originGame}</dd></>}
        {facts.originMark && <><dt>Origin mark</dt><dd><OriginMark mark={facts.originMark} /></dd></>}
        {met && <><dt>Met</dt><dd>{met}</dd></>}
        {facts.moves?.length > 0 && <><dt>Moves</dt><dd>{facts.moves.join(', ')}</dd></>}
        {awards && <><dt>Awards</dt><dd><RibbonStrip earned={facts.earned} limit={6} /> {awards}</dd></>}
        {facts.fatefulEncounter && <><dt>Encounter</dt><dd>Fateful encounter</dd></>}
        {facts.protected && <><dt>Atlas</dt><dd>Protected from moves</dd></>}
      </dl>
    </div>
    <div className="check" aria-live="polite">
      {check?.note && <p className="muted">{check.note}</p>}
      {check?.error && <p className="error">{check.error}</p>}
      {item && (item.refusal ? <p className="error">Can’t move: {item.refusal}</p> : <>
        <p>{item.move.kind === 'deposit' ? 'Can move to the Atlas Bank.' : 'Can enter this save.'}{item.returning && ' Atlas recognizes it; its history continues.'}</p>
        {item.backwards && <p><strong>Backward transfer.</strong> Not an official route.</p>}
        {[...item.changes, ...item.warnings].map(line => <p key={line} className="muted">{line}</p>)}
        {item.legality && <p className="muted">Legality check: {item.legality}</p>}
      </>)}
      {!check && <p className="muted">Checking…</p>}
      <div className="actions">
        {facts.atlasId && <button onClick={() => openProfile(facts.atlasId!)}>View Profile</button>}
        <button className="quiet danger" disabled={!release || facts.protected} title={facts.protected ? 'Turn off protection to release it.' : !release ? 'Apply or clear staged moves first.' : undefined}
          onClick={release}>Release…</button>
      </div>
    </div>
  </aside>;
}

function PickBar({ count, action, where, go, clear }: { count: number; action: string; where: string; go: () => void; clear: () => void }) {
  return <span className="pick-bar" role="group" aria-label="Chosen Pokémon">
    <strong>{count} chosen</strong>
    <button className="primary" onClick={go}>{action} {count} {where}</button>
    <button className="quiet" onClick={clear}>Clear</button>
  </span>;
}

export function Transfer({ state, setState, initialSave, initialBank, openProfile }: {
  state: State; setState: (s: State) => void; initialSave?: string; initialBank?: string; openProfile: (atlasId: string) => void;
}) {
  const [saveId, setSaveId] = useState(initialSave ?? state.saves[0]?.id ?? '');
  const [contents, setContents] = useState<SaveContents>();
  const [backups, setBackups] = useState<Backup[]>([]);
  const [saveBox, setSaveBox] = useState(0);
  const [bankBox, setBankBox] = useState(state.bank.entries.find(e => e.id === initialBank)?.box ?? 0);
  const [fromSave, setFromSave] = useState<number>();
  const [fromBank, setFromBank] = useState(initialBank);
  // Several Pokémon chosen at once (Cmd/Ctrl/Shift-click, or Select Several for touch and controllers).
  const [multi, setMulti] = useState(false);
  const [picked, setPicked] = useState<{ from: 'save' | 'bank'; keys: string[] }>();
  const [short, setShort] = useState('');
  const [staged, setStaged] = useState<Staged[]>([]);
  const [review, setReview] = useState<BatchPlan>();
  const [update, setUpdate] = useState<UpdatePreview>();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  // Set only after the host confirms a write: the Poké Ball clicks shut for that, never before.
  const [caught, setCaught] = useState(0);
  const [releasing, setReleasing] = useState<{ target: ReleaseTarget; name: string }>();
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

  // Staging only records intent. Nothing is read for writing or moved until Apply is confirmed.
  const leavingSave = (slot: number) => staged.find(s => s.move.kind === 'deposit' && s.move.box === box?.index && s.move.slot === slot);
  const arrivingSave = (slot: number) => staged.find(s => s.move.kind === 'withdraw' && s.move.box === box?.index && s.move.slot === slot);
  const arrivingBank = (slot: number) => staged.find(s => s.move.kind === 'deposit' && s.move.bankBox === bankBox && s.move.bankSlot === slot);
  const leavingBank = (id: string) => staged.find(s => s.move.bankId === id);

  const stageDeposit = (slot: number, bankSlot: number) => {
    const p = box?.pokemon.find(x => x.slot === slot);
    if (!box || !p || leavingSave(slot) || arrivingBank(bankSlot) || state.bank.entries.some(e => e.box === bankBox && e.slot === bankSlot)) return;
    setNotice(''); setFromSave(undefined);
    setStaged(list => [...list, { move: { kind: 'deposit', box: box.index, slot, bankBox, bankSlot }, look: p }]);
  };
  const stageWithdraw = (bankId: string, slot: number) => {
    const entry = state.bank.entries.find(e => e.id === bankId);
    const occupied = box?.pokemon.some(x => x.slot === slot) && !leavingSave(slot);
    if (!box || !entry || occupied || arrivingSave(slot) || leavingBank(bankId)) return;
    setNotice(''); setFromBank(undefined);
    setStaged(list => [...list, { move: { kind: 'withdraw', box: box.index, slot, bankId }, look: entry }]);
  };
  const unstage = (item: Staged) => setStaged(list => list.filter(s => s !== item &&
    // A withdrawal into a slot that is only free because of this deposit goes with it.
    !(item.move.kind === 'deposit' && s.move.kind === 'withdraw' && s.move.box === item.move.box && s.move.slot === item.move.slot)));

  // A drop stages into the slot under the pointer, else the first one that can take it.
  const freeSaveSlot = (slot: number) => !arrivingSave(slot) && (!box?.pokemon.some(x => x.slot === slot) || !!leavingSave(slot));
  const freeBankSlot = (slot: number) => !arrivingBank(slot) && !state.bank.entries.some(e => e.box === bankBox && e.slot === slot);
  const firstFree = (count: number, free: (slot: number) => boolean) => Array.from({ length: count }, (_, i) => i).find(free);
  const pick = (from: 'save' | 'bank', key: string) => {
    setShort(''); setFromSave(undefined); setFromBank(undefined);
    setPicked(p => {
      const keys = p?.from === from ? p.keys : [];
      const next = keys.includes(key) ? keys.filter(k => k !== key) : [...keys, key];
      return next.length ? { from, keys: next } : undefined;
    });
  };
  const isPicked = (from: 'save' | 'bank', key: string) => picked?.from === from && picked.keys.includes(key);
  // Stages every chosen Pokémon into the next free slots on the other side. Still only staging.
  const stagePicked = () => {
    if (!picked || !box) return;
    const add: Staged[] = [];
    const taken = new Set<number>();
    for (const key of picked.keys) {
      if (picked.from === 'save') {
        const p = box.pokemon.find(x => x.slot === Number(key));
        if (!p || leavingSave(p.slot)) continue;
        const bankSlot = Array.from({ length: 30 }, (_, i) => i).find(i => freeBankSlot(i) && !taken.has(i));
        if (bankSlot === undefined) break;
        taken.add(bankSlot);
        add.push({ move: { kind: 'deposit', box: box.index, slot: p.slot, bankBox, bankSlot }, look: p });
      } else {
        const entry = state.bank.entries.find(e => e.id === key);
        if (!entry || leavingBank(entry.id)) continue;
        const slot = Array.from({ length: box.slotCount }, (_, i) => i).find(i => freeSaveSlot(i) && !taken.has(i));
        if (slot === undefined) break;
        taken.add(slot);
        add.push({ move: { kind: 'withdraw', box: box.index, slot, bankId: entry.id }, look: entry });
      }
    }
    setShort(add.length < picked.keys.length ? `Only ${add.length} of ${picked.keys.length} fit in this box. Choose another box for the rest.` : '');
    setNotice(''); setStaged(list => [...list, ...add]); setPicked(undefined);
  };
  const several = (e: { metaKey: boolean; ctrlKey: boolean; shiftKey: boolean }) => multi || e.metaKey || e.ctrlKey || e.shiftKey;

  const drag = useSlotDrag((from, key, _to, under) => {
    if (busy) return;
    if (from === 'save') {
      const slot = under ?? firstFree(30, freeBankSlot);
      if (slot !== undefined) stageDeposit(Number(key), slot);
    } else {
      const slot = under ?? firstFree(box?.slotCount ?? 0, freeSaveSlot);
      if (slot !== undefined) stageWithdraw(key, slot);
    }
  });
  const dragLook = drag.ghost && (drag.ghost.from === 'save'
    ? box?.pokemon.find(x => x.slot === Number(drag.ghost!.key))
    : state.bank.entries.find(e => e.id === drag.ghost!.key));

  // The selected Pokémon, and the host's dry run of moving it now. Nothing is written by a preview.
  const selectedSave = fromSave !== undefined ? box?.pokemon.find(x => x.slot === fromSave) : undefined;
  const [bankFacts, setBankFacts] = useState<{ id: string; data: BankFacts }>();
  const [check, setCheck] = useState<{ key: string; item?: BatchItem; error?: string; note?: string }>();
  const checkKey = selectedSave ? `s:${box?.index}:${fromSave}:${contents?.hash}` : fromBank ? `b:${fromBank}:${box?.index}:${contents?.hash}` : '';
  useEffect(() => {
    if (!fromBank) return;
    let live = true;
    request<BankFacts>('bank_detail', { bankId: fromBank }).then(data => { if (live) setBankFacts({ id: fromBank, data }); }).catch(() => {});
    return () => { live = false; };
  }, [fromBank]);
  useEffect(() => {
    if (!checkKey || !contents || !box) return;
    let live = true;
    const done = (result: { item?: BatchItem; error?: string; note?: string }) => { if (live) setCheck({ key: checkKey, ...result }); };
    let move: Move | undefined;
    if (selectedSave) {
      const bankSlot = firstFree(30, freeBankSlot);
      if (bankSlot === undefined) { done({ note: 'This Bank box is full. Choose another box to store it.' }); return; }
      move = { kind: 'deposit', box: box.index, slot: selectedSave.slot, bankBox, bankSlot };
    } else if (fromBank) {
      const slot = firstFree(box.slotCount, freeSaveSlot);
      if (slot === undefined) { done({ note: `No free slot in ${box.name}. Choose another box to check it.` }); return; }
      move = { kind: 'withdraw', box: box.index, slot, bankId: fromBank };
    }
    if (!move) return;
    request<BatchPlan>('preview_batch', { saveId, expectedHash: contents.hash, moves: [move] })
      .then(plan => done({ item: plan.items[0] }))
      .catch(e => done({ error: text(e) }));
    return () => { live = false; };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [checkKey, bankBox, staged.length]);
  const summary = selectedSave ? { facts: selectedSave as Pokemon, where: `${state.saves.find(s => s.id === saveId)?.name ?? 'This save'}, ${box?.name}` }
    : fromBank ? { facts: bankFacts?.id === fromBank ? { ...bankFacts.data, protected: chosenBank?.protected } : undefined, where: `Atlas Bank, box ${(chosenBank?.box ?? 0) + 1}` } : undefined;

  const reviewMoves = () => run(async () => {
    if (!contents) return;
    setNotice('');
    setReview(await request<BatchPlan>('preview_batch', { saveId, expectedHash: contents.hash, moves: staged.map(s => s.move) }));
  });
  const accepted = review?.items.filter(i => !i.refusal) ?? [];
  const apply = () => run(async () => {
    if (!review || accepted.length === 0) return;
    // The exact reviewed request is kept, so a retry after a lost response repeats nothing.
    const next = await request<State>('apply_batch', {
      operationId: review.operationId, saveId: review.saveId, expectedHash: review.expectedHash, moves: accepted.map(i => i.move),
    });
    setState(next);
    setNotice(`Moved ${accepted.length} Pokémon.`);
    setCaught(c => c + 1);
    setReview(undefined); setStaged([]); setFromBank(undefined);
    await load(saveId);
  });
  const closeReview = () => {
    setReview(undefined);
    // An unconfirmed apply may still have committed: drop the staging and reload.
    if (error) { setStaged([]); void run(async () => { setState(await request<State>('state')); await load(saveId); }); }
  };

  if (state.saves.length === 0) return <><h1 className="page-title">Transfer</h1>
    <div className="empty"><div className="empty-art"><PokeBall size={44} /></div><h2>No saves to move between yet</h2><p>Add a save in Games, then move Pokémon between it and the Atlas Bank.</p></div></>;
  const current = state.saves.find(s => s.id === saveId);

  return <>
    <header className="page-head"><h1 className="page-title">Transfer</h1></header>
    <div className="route">
      <label className="place"><Cover game={current?.game} small /><span><small>From</small>
        <select aria-label="Save" value={saveId} disabled={staged.length > 0} onChange={e => { setSaveId(e.target.value); setSaveBox(0); setNotice(''); }}>
          {state.saves.map(s => <option key={s.id} value={s.id}>{s.name} · {s.game}</option>)}
        </select></span></label>
      <ArrowLeftRight className="swap" size={20} aria-hidden="true" />
      <div className="place"><span className="bank-badge"><img src="/atlas-logo.png" alt="" /></span><span><small>To</small><strong>Atlas Bank</strong></span></div>
    </div>
    {error && !review && !update && <p role="alert" className="error">{error}</p>}
    {notice && <p role="status" className="success">{caught > 0 && <PokeBall key={caught} size={22} mood="catch" />}{notice}</p>}
    {contents?.readOnlyReason && <p className="error">{contents.readOnlyReason}</p>}
    <div className="columns">
      <section aria-label="Save box" data-panel="save">
        <Pager title={box?.name ?? 'Reading…'} index={saveBox} count={contents?.boxes.length ?? 1} onChange={i => { setSaveBox(i); setFromSave(undefined); if (picked?.from === 'save') setPicked(undefined); }} />
        <div className="grid">
          {Array.from({ length: box?.slotCount ?? 30 }, (_, slot) => {
            const p = box?.pokemon.find(x => x.slot === slot);
            const leaving = leavingSave(slot);
            const arriving = arrivingSave(slot);
            const here = p && !leaving ? p : undefined;
            const free = !here && !arriving;
            const label = arriving ? `${arriving.look.speciesName} staged into save slot ${slot + 1}`
              : leaving ? `${leaving.look.speciesName} staged out of save slot ${slot + 1}`
                : p ? `${p.speciesName}, save slot ${slot + 1}` : `Empty save slot ${slot + 1}`;
            return <button key={slot} aria-label={label} data-held={here ? '' : undefined}
              className={arriving ? 'arriving' : leaving ? 'leaving' : (fromSave === slot && p) || isPicked('save', String(slot)) ? 'selected' : ''}
              // Drop targets are never disabled: WebKit does not reliably deliver drag events to disabled buttons.
              disabled={busy || !contents}
              onPointerDown={here ? drag.grab('save', String(slot)) : undefined}
              data-slot={slot}
              onClick={event => {
                if (drag.wasDrag()) return;
                if (arriving) unstage(arriving);
                else if (here && several(event)) pick('save', String(slot));
                else if (here) { setFromSave(slot); setFromBank(undefined); setPicked(undefined); }
                else if (fromBank) stageWithdraw(fromBank, slot);
                else if (leaving) unstage(leaving);
              }}>
              {(arriving || p) && <><Sprite box look={arriving?.look ?? p!} />{(arriving?.look ?? p!).shiny && <Shiny />}</>}
            </button>;
          })}
        </div>
        <footer>
          {picked?.from === 'save' ? <PickBar count={picked.keys.length} action="Store" where="in the Bank" go={stagePicked} clear={() => setPicked(undefined)} />
            : <span>{short || (fromBank ? `Choose a save slot for ${chosenBank?.speciesName}.` : fromSave !== undefined ? 'Choose an empty Bank slot.' : 'Drag Pokémon between the boxes. Cmd-click to choose several.')}</span>}
          <button className={multi ? 'quiet on' : 'quiet'} aria-pressed={multi} onClick={() => { setMulti(!multi); setPicked(undefined); }}>Select several</button>
        </footer>
        <div className="toolbar"><button className="quiet" disabled={busy || !contents || staged.length > 0} onClick={() => run(async () => {
          const save = state.saves.find(s => s.id === saveId)!;
          setNotice('');
          const extension = /\.[^.]+$/.exec(save.filename)?.[0] ?? '.sav';
          const done = await exportSave(saveId, `${save.name} (Atlas)${extension}`);
          if (done) setNotice(`Exported “${done.filename}”. Back up your game’s current save before replacing it.`);
        })}>Export save…</button>
          <button className="quiet" disabled={busy || !contents || staged.length > 0} onClick={() => run(async () => {
            setNotice('');
            setUpdate(await prepareUpdate(saveId) ?? undefined);
          })}>Update from file…</button></div>
        {backups.length > 0 && <details><summary>{backups.length} backup{backups.length === 1 ? '' : 's'}</summary>
          <ul>{backups.map(b => <li key={b.backupId}>{new Date(b.createdUtc).toLocaleString()} · {b.changeDescription}</li>)}</ul>
        </details>}
      </section>

      <section aria-label="Bank" data-panel="bank">
        <Pager title={`Bank ${bankBox + 1}`} index={bankBox} count={state.bank.boxCount} onChange={setBankBox} />
        <div className="grid">
          {Array.from({ length: 30 }, (_, slot) => {
            const e = state.bank.entries.find(x => x.box === bankBox && x.slot === slot);
            const arriving = arrivingBank(slot);
            const leaving = e ? leavingBank(e.id) : undefined;
            const label = arriving ? `${arriving.look.speciesName} staged into Bank slot ${slot + 1}`
              : leaving ? `${e!.speciesName} staged out of Bank slot ${slot + 1}`
                : e ? `${e.speciesName}, Bank slot ${slot + 1}` : `Empty Bank slot ${slot + 1}`;
            return <button key={slot} aria-label={label} data-held={e && !leaving ? '' : undefined}
              className={arriving ? 'arriving' : leaving ? 'leaving' : e && (e.id === fromBank || isPicked('bank', e.id)) ? 'selected' : ''}
              disabled={busy}
              onPointerDown={e && !leaving ? drag.grab('bank', e.id) : undefined}
              data-slot={slot}
              onClick={event => {
                if (drag.wasDrag()) return;
                if (arriving) unstage(arriving);
                else if (leaving) unstage(leaving);
                else if (e && several(event)) pick('bank', e.id);
                else if (e) { setPicked(undefined); setFromBank(e.id); setFromSave(undefined); setNotice(''); }
                else if (fromSave !== undefined) stageDeposit(fromSave, slot);
              }}>
              {(arriving || e) && <><Sprite box look={arriving?.look ?? e!} />{(arriving?.look ?? e!).shiny && <Shiny />}</>}
            </button>;
          })}
        </div>
        <footer>{picked?.from === 'bank' ? <PickBar count={picked.keys.length} action="Move" where="into this save" go={stagePicked} clear={() => setPicked(undefined)} /> : <span>{chosenBank ? `${chosenBank.speciesName} · from ${chosenBank.sourceName}` : `${state.bank.entries.length} stored`}</span>}</footer>
      </section>
    </div>

    {summary && <Summary facts={summary.facts} where={summary.where} check={check?.key === checkKey ? check : undefined} openProfile={openProfile}
      release={staged.length || busy || !contents || !box || !summary.facts ? undefined : () => setReleasing({
        name: displayName(summary.facts!),
        target: selectedSave ? { kind: 'save', saveId, box: box.index, slot: selectedSave.slot, hash: contents.hash, place: summary.where }
          : { kind: 'bank', bankId: fromBank!, place: 'the Atlas Bank' },
      })} />}

    {releasing && <ReleaseDialog name={releasing.name} target={releasing.target} onClose={() => setReleasing(undefined)}
      onDone={next => {
        setReleasing(undefined); setState(next); setFromSave(undefined); setFromBank(undefined);
        setNotice(`${releasing.name} was released. You can restore it from Released on the Pokémon screen.`);
        void run(() => load(saveId));
      }} />}

    {drag.ghost && dragLook && <div className="drag-ghost" aria-hidden="true" style={{ left: drag.ghost.x, top: drag.ghost.y }}><Sprite box look={dragLook} /></div>}

    {staged.length > 0 && <div className="apply-bar" role="region" aria-label="Staged moves">
      <span>{plural(staged.length)} staged. Click a highlighted slot to undo it.</span>
      <button disabled={busy} onClick={() => { setStaged([]); setFromSave(undefined); setFromBank(undefined); }}>Clear</button>
      <button className="primary" disabled={busy || !contents} onClick={reviewMoves}>Apply {plural(staged.length)}…</button>
    </div>}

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

    {review && <Dialog title="Review moves" onClose={closeReview} busy={busy} disabled={accepted.length === 0}
      confirm={error ? 'Retry' : `Move ${accepted.length} Pokémon`} onConfirm={apply}>
      <ul className="moves">{review.items.map((item, i) => <li key={i} className={item.refusal ? 'refused' : ''}>
        <strong>{item.nickname && item.nickname.toLowerCase() !== item.speciesName.toLowerCase() ? `${item.nickname} · ${item.speciesName}` : item.speciesName}</strong>
        {' '}{item.refusal ? 'stays where it is' : item.move.kind === 'deposit' ? 'to the Bank' : 'into the save'}
        {item.refusal && <small className="error">{item.refusal}</small>}
        {!item.refusal && item.returning && <small>Atlas recognizes this Pokémon. Its history continues.</small>}
        {!item.refusal && item.backwards && <small><strong>Backward transfer.</strong> This is not an official route.</small>}
        {!item.refusal && [...item.changes, ...item.warnings].map(line => <small key={line}>{line}</small>)}
        {!item.refusal && item.legality && <small>Legality check: {item.legality}</small>}
      </li>)}</ul>
      <p className="muted">All moves are written together, with one backup first. Your original file is not changed.</p>
      {error && <p role="alert" className="error">{error} Success is not confirmed.</p>}
    </Dialog>}
  </>;
}
