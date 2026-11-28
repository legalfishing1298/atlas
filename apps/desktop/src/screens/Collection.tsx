import { ArrowLeftRight, Feather, Heart, Lock, Search, Shield, Undo2 } from 'lucide-react';
import { useEffect, useState } from 'react';
import { pokemonNotes, request, setPokemonNotes, type BankEntry, type BankFacts, type PokemonNotes, type ReleasedEntry, type State } from '../api';
import { Dialog } from '../components';
import { newOperationId, ReleaseDialog } from '../release';
import { PokeBall } from '../art';
import { Empty, Loading, Pager, Shiny, Sprite, Types } from '../components';
import { dexNumber, genderMark } from '../games';
import { BallIcon, ItemIcon, OriginMark, RibbonStrip } from '../pokesprite';

type Filter = 'all' | 'shiny' | 'protected' | 'released';
type Sort = 'box' | 'dex' | 'level' | 'name' | 'recent';
const SORTS: Record<Exclude<Sort, 'box'>, (a: BankEntry, b: BankEntry) => number> = {
  dex: (a, b) => a.species - b.species, level: (a, b) => b.level - a.level,
  name: (a, b) => a.speciesName.localeCompare(b.speciesName), recent: (a, b) => (b.addedUtc ?? '').localeCompare(a.addedUtc ?? ''),
};
export const displayName = (p: { nickname: string; speciesName: string }) =>
  p.nickname.trim() && p.nickname.trim().toLowerCase() !== p.speciesName.toLowerCase() ? p.nickname.trim() : p.speciesName;

/** Atlas's own marks on one Pokémon. Protection is enforced by the host, so the toggle only shows what it stored. */
export function Marks({ atlasId, onChange }: { atlasId: string; onChange?: (n: PokemonNotes) => void }) {
  const [notes, setNotes] = useState<PokemonNotes>();
  const [error, setError] = useState('');
  useEffect(() => { let live = true; setNotes(undefined); void pokemonNotes(atlasId).then(n => { if (live) setNotes(n); }).catch(() => {}); return () => { live = false; }; }, [atlasId]);
  const save = (change: Partial<PokemonNotes>) => {
    if (!notes) return;
    setError('');
    void setPokemonNotes(atlasId, { ...notes, ...change }).then(n => { setNotes(n); onChange?.(n); }).catch(e => setError(String(e)));
  };
  return <div className="marks">
    <button className={notes?.favorite ? 'mark-fav on' : 'mark-fav'} aria-pressed={!!notes?.favorite} disabled={!notes} onClick={() => save({ favorite: !notes!.favorite })}>
      <Heart size={16} /> {notes?.favorite ? 'Favourite' : 'Favourite'}</button>
    <button className={notes?.protected ? 'mark-lock on' : 'mark-lock'} aria-pressed={!!notes?.protected} disabled={!notes} onClick={() => save({ protected: !notes!.protected })}
      title="A protected Pokémon can’t be moved until protection is turned off.">
      {notes?.protected ? <Lock size={16} /> : <Shield size={16} />} {notes?.protected ? 'Protected' : 'Protect'}</button>
    {error && <small className="error" role="alert">{error}</small>}
  </div>;
}

/** Released Pokémon: restore one to the Bank, or remove it from Atlas for good after a clear confirmation. */
function ReleasedPanel({ entry, setState, cleared }: { entry: ReleasedEntry; setState: (s: State) => void; cleared: (text: string) => void }) {
  const [purging, setPurging] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [operationId] = useState(newOperationId);
  const name = displayName(entry);
  const act = async (method: 'restore_released' | 'purge_released', text: string) => {
    setBusy(true); setError('');
    try { setState(await request<State>(method, { operationId, releasedIds: [entry.id] })); setPurging(false); cleared(text); }
    catch (e) { setError(`${e instanceof Error ? e.message : String(e)} Nothing is confirmed.`); } finally { setBusy(false); }
  };
  return <>
    <div className="portrait released"><Sprite look={entry} /></div>
    <div><p className="dex">{dexNumber(entry.species)}</p><h2>{name}</h2>
      <p className="muted">Lv. {entry.level} · from {entry.sourceName}</p>
      <p className="muted">Released {new Date(entry.releasedUtc).toLocaleDateString()}</p></div>
    {error && <p role="alert" className="error">{error}</p>}
    <div className="actions">
      <button className="primary" disabled={busy} onClick={() => void act('restore_released', `${name} is back in the Atlas Bank.`)}><Undo2 size={15} /> Restore to the Bank</button>
      <button className="quiet danger" disabled={busy} onClick={() => setPurging(true)}>Delete for good…</button>
    </div>
    {purging && <Dialog title={`Delete ${name} for good`} busy={busy} confirm={error ? 'Retry' : 'Delete for good'} onClose={() => setPurging(false)}
      onConfirm={() => void act('purge_released', `${name} was removed from Atlas.`)}>
      <p>{name} will be removed from Atlas permanently. This can’t be undone from Atlas.</p>
      <p className="muted">If the same Pokémon turns up again in an old save, Atlas will recognise it and won’t take it in as new.</p>
      {error && <p role="alert" className="error">{error}</p>}
    </Dialog>}
  </>;
}

export function Collection({ state, setState, move, openProfile, refresh }: {
  state: State; setState: (s: State) => void; move: (bankId: string) => void; openProfile: (atlasId: string) => void; refresh: () => void;
}) {
  const [releasing, setReleasing] = useState(false);
  const [said, setSaid] = useState('');
  const [box, setBox] = useState(0);
  const [slide, setSlide] = useState<'left' | 'right'>();
  const [query, setQuery] = useState('');
  const [filter, setFilter] = useState<Filter>('all');
  const [sort, setSort] = useState<Sort>('box');
  const [selected, setSelected] = useState<string>();
  const [bounce, setBounce] = useState(0);
  const [detail, setDetail] = useState<{ id: string; data?: BankFacts; error?: string }>();
  const entry = state.bank.entries.find(e => e.id === selected);

  useEffect(() => {
    if (!selected) return;
    let live = true;
    setDetail({ id: selected });
    request<BankFacts>('bank_detail', { bankId: selected })
      .then(data => { if (live) setDetail({ id: selected, data }); })
      .catch(e => { if (live) setDetail({ id: selected, error: String(e) }); });
    return () => { live = false; };
  }, [selected]);

  const needle = query.trim().toLowerCase();
  const matches = (e: BankEntry) => `${e.speciesName} ${e.nickname} ${e.sourceName}`.toLowerCase().includes(needle)
    && (filter === 'all' || (filter === 'shiny' ? e.shiny : !!e.protected));
  const flat = !!needle || filter !== 'all' || sort !== 'box';
  const releasedList = (state.released ?? []).filter(e => `${e.speciesName} ${e.nickname} ${e.sourceName}`.toLowerCase().includes(needle));
  const chosenReleased = filter === 'released' ? state.released?.find(e => e.id === selected) : undefined;
  const choose = (id: string) => { setSelected(id); setBounce(b => b + 1); };
  const slot = (e: BankEntry | undefined, key: string | number, label: string) =>
    <button key={key} className={e && e.id === selected ? 'selected' : ''} disabled={!e} aria-label={e ? `${e.speciesName}, ${label}` : `Empty ${label}`}
      onClick={() => choose(e!.id)} onDoubleClick={() => e?.atlasId && openProfile(e.atlasId)}>
      {e && <><span className="hop" key={e.id === selected ? bounce : 0}><Sprite box look={e} /></span>{e.shiny && <Shiny />}{e.protected && <Lock className="locked" size={11} />}</>}
    </button>;
  const turn = (next: number) => { setSlide(next > box || (box === state.bank.boxCount - 1 && next === 0) ? 'left' : 'right'); setBox(next); };
  const data = detail?.id === selected ? detail?.data : undefined;
  const found = state.bank.entries.filter(matches);
  if (sort !== 'box') found.sort(SORTS[sort]);

  return <>
    <header className="page-head">
      <h1 className="page-title">Pokémon</h1>
      <span className="muted">{state.bank.entries.length} in the Atlas Bank</span>
      <span className="spacer" />
      <label className="search"><Search size={15} /><input type="search" aria-label="Search collection" placeholder="Search" value={query} onChange={e => setQuery(e.target.value)} /></label>
    </header>
    <div className="filters">
      <div className="chips" role="group" aria-label="Filter">
        {(['all', 'shiny', 'protected'] as const).map(f => <button key={f} aria-pressed={filter === f} onClick={() => { setFilter(f); setSelected(undefined); }}>{f === 'all' ? 'All' : f === 'shiny' ? 'Shiny' : 'Protected'}</button>)}
        <button aria-pressed={filter === 'released'} onClick={() => { setFilter('released'); setSelected(undefined); }}><Feather size={13} /> Released <i>{state.released?.length ?? 0}</i></button>
      </div>
      <span className="spacer" />
      <select aria-label="Sort" value={sort} onChange={e => setSort(e.target.value as Sort)}>
        <option value="box">Box order</option><option value="dex">Pokédex number</option><option value="level">Level</option><option value="name">Name</option><option value="recent">Recently stored</option>
      </select>
    </div>
    <div className="split">
      <section aria-label="Bank">
        {said && <p role="status" className="toast">{said}</p>}
        {filter === 'released'
          ? (releasedList.length ? <div className="grid">{releasedList.map(e => <button key={e.id} className={e.id === selected ? 'selected' : ''}
              aria-label={`${e.speciesName}, released`} onClick={() => choose(e.id)}><span className="hop released-sprite" key={e.id === selected ? bounce : 0}><Sprite box look={e} /></span></button>)}</div>
            : <Empty art={<Feather size={40} />} title="Nobody here"><p>Pokémon you release wait here until you restore them or delete them for good.</p></Empty>)
          : flat
          ? <div className="grid">{found.map(e => slot(e, e.id, `Bank ${e.box + 1}, slot ${e.slot + 1}`))}</div>
          : <>
            <Pager title={`Bank ${box + 1}`} index={box} count={state.bank.boxCount} onChange={turn} />
            <div className={`grid box-${slide ?? 'still'}`} key={box}>{Array.from({ length: 30 }, (_, i) => slot(state.bank.entries.find(e => e.box === box && e.slot === i), i, `Bank slot ${i + 1}`))}</div>
          </>}
        {filter !== 'released' && flat && found.length === 0 && <p className="muted center">No Pokémon match.</p>}
      </section>

      <aside className="inspector" aria-label="Pokémon details">
        {filter === 'released' ? (chosenReleased ? <ReleasedPanel key={chosenReleased.id} entry={chosenReleased} setState={setState} cleared={text => { setSelected(undefined); setSaid(text); }} />
          : <Empty art={<Feather size={36} />} title="Released Pokémon"><p>Choose one to restore it.</p></Empty>)
        : !entry ? (state.bank.entries.length
          ? <Empty art={<PokeBall size={40} />} title="Choose a Pokémon"><p>Its details appear here. Double-click for its profile.</p></Empty>
          : <Empty art={<span className="sleepy"><PokeBall size={40} /><i>z</i><i>z</i></span>} title="No Pokémon in the Bank yet"><p>There’s room for plenty of friends. Use Transfer to bring some over from a save.</p></Empty>)
          : <>
            <div className="portrait"><span className="hop" key={bounce}><Sprite look={entry} /></span></div>
            <div>
              <p className="dex">{dexNumber(entry.species)}</p>
              <h2>{displayName(entry)} <span className="muted">{genderMark(entry.gender)}</span>{entry.shiny && <Shiny />}</h2>
              <p className="muted">{displayName(entry) !== entry.speciesName && `${entry.speciesName} · `}Lv. {entry.level}</p>
              {data?.types && <p className="type-row"><Types types={data.types} /></p>}
            </div>
            {entry.atlasId && <Marks atlasId={entry.atlasId} onChange={refresh} />}
            <dl>
              <dt>From</dt><dd>{entry.sourceName}</dd>
              {data && <>
                <dt>Trainer</dt><dd>{data.originalTrainer || '—'}</dd>
                <dt>Nature</dt><dd>{data.nature || '—'}</dd>
                <dt>Ability</dt><dd>{data.ability || '—'}</dd>
                <dt>Held item</dt><dd className="with-icon"><ItemIcon id={data.heldItemId} name={data.item} />{data.item || 'None'}</dd>
                {data.ball && <><dt>Poké Ball</dt><dd className="with-icon"><BallIcon id={data.ballId} name={data.ball} />{data.ball}</dd></>}
                {data.originMark && <><dt>Origin mark</dt><dd><OriginMark mark={data.originMark} /></dd></>}
                {data.earned && data.earned.length > 0 && <><dt>Ribbons</dt><dd><RibbonStrip earned={data.earned} limit={6} /></dd></>}
              </>}
            </dl>
            {!data && !detail?.error && <Loading label="Reading…" />}
            {detail?.error && <p role="alert" className="error">{detail.error}</p>}
            <div className="actions">
              {entry.atlasId && <button onClick={() => openProfile(entry.atlasId!)}>View Profile</button>}
              <button className="primary" disabled={entry.protected} onClick={() => move(entry.id)}><ArrowLeftRight size={15} /> Move to a save…</button>
              <button className="quiet danger" disabled={entry.protected} title={entry.protected ? 'Turn off protection to release it.' : undefined} onClick={() => setReleasing(true)}>Release…</button>
            </div>
            {releasing && <ReleaseDialog name={displayName(entry)} target={{ kind: 'bank', bankId: entry.id, place: 'the Atlas Bank' }} onClose={() => setReleasing(false)}
              onDone={next => { setReleasing(false); setState(next); setSelected(undefined); setSaid(`${displayName(entry)} was released. You can restore it from Released.`); }} />}
          </>}
      </aside>
    </div>
  </>;
}
