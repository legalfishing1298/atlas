import { useEffect, useState } from 'react';
import { request, type BankEntry, type BankFacts, type State } from '../api';
import { Pager, Sprite } from '../components';

const STATS = ['HP', 'Attack', 'Defense', 'Sp. Atk', 'Sp. Def', 'Speed'];

export function Collection({ state, move }: { state: State; move: (bankId: string) => void }) {
  const [box, setBox] = useState(0);
  const [query, setQuery] = useState('');
  const [selected, setSelected] = useState<string>();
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
  const matches = (e: BankEntry) => `${e.speciesName} ${e.nickname} ${e.sourceName}`.toLowerCase().includes(needle);
  const slot = (e: BankEntry | undefined, key: string | number, label: string) =>
    <button key={key} className={e && e.id === selected ? 'selected' : ''} disabled={!e} aria-label={e ? `${e.speciesName}, ${label}` : `Empty ${label}`} onClick={() => setSelected(e!.id)}>
      {e && <><Sprite look={e} />{e.shiny && <span className="shiny">★</span>}</>}
    </button>;
  const data = detail?.id === selected ? detail?.data : undefined;

  return <div className="split">
    <section aria-label="Bank">
      <div className="toolbar">
        <input type="search" aria-label="Search collection" placeholder="Search" value={query} onChange={e => setQuery(e.target.value)} />
      </div>
      {needle
        ? <div className="grid">{state.bank.entries.filter(matches).map(e => slot(e, e.id, `Bank ${e.box + 1}, slot ${e.slot + 1}`))}</div>
        : <>
          <Pager title={`Bank ${box + 1}`} index={box} count={state.bank.boxCount} onChange={setBox} />
          <div className="grid">{Array.from({ length: 30 }, (_, i) => slot(state.bank.entries.find(e => e.box === box && e.slot === i), i, `Bank slot ${i + 1}`))}</div>
        </>}
      {needle && !state.bank.entries.some(matches) && <p className="muted">No Pokémon match “{query}”.</p>}
    </section>

    <aside className="inspector" aria-label="Pokémon details">
      {!entry ? <p className="muted">{state.bank.entries.length ? 'Select a Pokémon to see its details.' : 'Your collection is empty. Use Transfer to move Pokémon out of a save.'}</p> : <>
        <div className="portrait"><Sprite look={entry} /></div>
        <h2>{entry.nickname.trim() || entry.speciesName} <span className="muted">{entry.gender === 1 ? '♀' : data?.gender === 0 ? '♂' : ''}</span></h2>
        <p className="muted">{entry.speciesName} · Lv. {entry.level}{entry.shiny ? ' · Shiny' : ''}</p>
        <dl>
          <dt>From</dt><dd>{entry.sourceName}</dd>
          <dt>Generation</dt><dd>{entry.generation}</dd>
          {data && <>
            <dt>Original Trainer</dt><dd>{data.originalTrainer || '—'}</dd>
            <dt>Nature</dt><dd>{data.nature || '—'}</dd>
            <dt>Ability</dt><dd>{data.ability || '—'}</dd>
            <dt>Held item</dt><dd>{data.item || '—'}</dd>
            <dt>Moves</dt><dd>{data.moves.join(', ') || '—'}</dd>
          </>}
        </dl>
        {detail?.error && <p role="alert" className="error">{detail.error}</p>}
        {data && <table className="stats">
          <thead><tr><th scope="col">Stat</th><th scope="col">IV</th><th scope="col" /><th scope="col">EV</th></tr></thead>
          <tbody>{STATS.map((name, i) => <tr key={name}>
            <th scope="row">{name}</th><td>{data.ivs[i]}</td>
            {/* Gen 1-2 values stop at 15, later ones at 31. */}
            <td className="bar"><span style={{ width: `${Math.min(100, (data.ivs[i]! / (entry.generation < 3 ? 15 : 31)) * 100)}%` }} /></td>
            <td>{data.evs[i]}</td>
          </tr>)}</tbody>
        </table>}
        {data && data.journey?.length > 0 && <div>
          <h3>Journey</h3>
          <ol className="journey">{data.journey.map(step => <li key={step.at}>
            {step.kind === 'deposit' ? 'From' : 'Into'} {step.saveName ?? 'a save'} <time dateTime={step.at}>{new Date(step.at).toLocaleDateString()}</time>
          </li>)}</ol>
        </div>}
        <button className="primary" onClick={() => move(entry.id)}>Move to a save…</button>
      </>}
    </aside>
  </div>;
}
