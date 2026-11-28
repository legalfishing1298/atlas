import { ChevronLeft, Feather, Flag, House, Sparkles, Undo2 } from 'lucide-react';
import { useEffect, useState } from 'react';
import { pokemonProfile, request, setPokemonNotes, type PokemonProfile, type State } from '../api';
import { newOperationId, ReleaseDialog } from '../release';
import { Cover, PokeBall } from '../art';
import { Loading, Shiny, Sprite, Tabs, Types } from '../components';
import { dexNumber, genderMark, TYPE_COLORS } from '../games';
import { displayName, Marks } from './Collection';
import { BallIcon, describe, expand, ItemIcon, OriginMark, RibbonIcon } from '../pokesprite';

type Tab = 'overview' | 'stats' | 'moves' | 'ribbons' | 'journey' | 'notes';
const TABS = [['overview', 'Overview'], ['stats', 'Stats'], ['moves', 'Moves'], ['ribbons', 'Ribbons'], ['journey', 'Journey'], ['notes', 'Notes']] as const;
const STATS = ['HP', 'Attack', 'Defense', 'Sp. Atk', 'Sp. Def', 'Speed'];
// Radar axes run clockwise from the top: HP, Attack, Defense, Speed, Sp. Def, Sp. Atk, as in the games' summary screens.
const AXES = [0, 1, 2, 5, 4, 3];

/** The Pokémon's six stats on one shape, scaled to a common ceiling so shapes compare between Pokémon. */
function Radar({ stats }: { stats: number[] }) {
  const ceiling = Math.max(200, ...stats);
  const point = (i: number, r: number) => {
    const a = -Math.PI / 2 + (i * Math.PI) / 3;
    return [100 + Math.cos(a) * r, 100 + Math.sin(a) * r] as const;
  };
  const ring = (r: number) => AXES.map((_, i) => point(i, r).join(',')).join(' ');
  const shape = AXES.map((s, i) => point(i, ((stats[s] ?? 0) / ceiling) * 78).join(',')).join(' ');
  return <svg className="radar" viewBox="-30 -14 260 228" role="img" aria-label={`Stats: ${STATS.map((n, i) => `${n} ${stats[i]}`).join(', ')}`}>
    {[26, 52, 78].map(r => <polygon key={r} points={ring(r)} className="ring" />)}
    {AXES.map((_, i) => { const [x, y] = point(i, 78); return <line key={i} x1="100" y1="100" x2={x} y2={y} className="ring" />; })}
    <polygon points={shape} className="shape" />
    {AXES.map((s, i) => { const [x, y] = point(i, 96); return <text key={s} x={x} y={y} textAnchor="middle" dominantBaseline="middle">
      <tspan className="axis">{STATS[s]}</tspan><tspan x={x} dy="13" className="value">{stats[s]}</tspan></text>; })}
  </svg>;
}

const JOURNEY = {
  registered: [<House key="i" size={16} />, 'Arrived in Atlas'], deposit: [<PokeBall key="i" size={16} />, 'Stored in the Atlas Bank'],
  withdraw: [<Flag key="i" size={16} />, 'Set off on a new adventure'], update: [<Sparkles key="i" size={16} />, 'Seen again after play'],
  release: [<Feather key="i" size={16} />, 'Released'], 'bank-release': [<Feather key="i" size={16} />, 'Released'],
  restore: [<Undo2 key="i" size={16} />, 'Restored to the Atlas Bank'],
} as const;

export function Profile({ atlasId, back, backLabel, setState }: { atlasId: string; back: () => void; backLabel: string; setState: (s: State) => void }) {
  const [profile, setProfile] = useState<PokemonProfile>();
  const [error, setError] = useState('');
  const [tab, setTab] = useState<Tab>('overview');
  const [ribbon, setRibbon] = useState<{ id: string; tier?: number }>();
  const [text, setText] = useState('');
  const [saved, setSaved] = useState('');
  const [releasing, setReleasing] = useState(false);
  const [reload, setReload] = useState(0);
  const [done, setDone] = useState('');
  useEffect(() => {
    let live = true;
    setProfile(undefined); setError('');
    pokemonProfile(atlasId).then(p => { if (live) { setProfile(p); setText(p.notes?.notes ?? ''); } }).catch(e => { if (live) setError(e instanceof Error ? e.message : String(e)); });
    return () => { live = false; };
  }, [atlasId, reload]);

  const head = <button className="link back" data-gamepad-back onClick={back}><ChevronLeft size={16} /> {backLabel}</button>;
  if (error) return <>{head}<p role="alert" className="error">{error}</p></>;
  if (!profile) return <>{head}<Loading label="Opening the summary…" /></>;
  const p = profile;
  const tint = TYPE_COLORS[p.types?.[0] ?? ''] ?? '#6d6a86';
  const met = [p.metLocation, p.metLevel ? `Lv. ${p.metLevel}` : '', p.metDate].filter(Boolean);
  // Earned ones expanded (a Gen 3 contest count of 3 is three ribbons); unearned ones only where still obtainable.
  const owned = expand(p.ribbonList.filter(r => r.earned).map(r => ({ id: r.id, count: r.count, isMark: r.isMark })));
  const open = p.ribbonList.filter(r => !r.earned && r.obtainable);
  const ribbons = owned.filter(r => !r.isMark), marks = owned.filter(r => r.isMark);
  const earned = ribbons.length;
  const chosen = ribbon && { ...describe(ribbon.id, ribbon.tier, p.ribbonList.find(r => r.id === ribbon.id)?.name), entry: p.ribbonList.find(r => r.id === ribbon.id) };
  const title = p.affixedRibbon ? describe(p.affixedRibbon).title : undefined;
  const tile = (r: { key: string; id: string; tier?: number }, has: boolean) => <button key={r.key} className={has ? 'ribbon earned' : 'ribbon'}
    aria-pressed={ribbon?.id === r.id && ribbon?.tier === r.tier} aria-label={`${describe(r.id, r.tier).name}${has ? ', earned' : ', not earned'}`}
    onClick={() => setRibbon({ id: r.id, tier: r.tier })}><RibbonIcon id={r.id} tier={r.tier} earned={has} /></button>;

  return <>
    {head}
    <section className="profile-head" style={{ '--tint': tint } as React.CSSProperties}>
      <div className="portrait big"><span className="hop"><Sprite look={p} /></span>{p.shiny && <span className="sparkles"><i /><i /><i /></span>}</div>
      <div className="who">
        <p className="dex">{dexNumber(p.species)} · {p.speciesName}</p>
        <h1>{displayName(p)} <span className="gender">{genderMark(p.gender)}</span>{p.shiny && <Shiny />}</h1>
        {title && <p className="title-line">{displayName(p)} {title}</p>}
        <p className="type-row"><Types types={p.types} /><span className="level">Lv. {p.level}</span></p>
        <Marks atlasId={atlasId} />
        <div className="actions">
          {p.place?.kind === 'released'
            ? <button onClick={() => { const id = p.place!.kind === 'released' ? p.place!.id : ''; void request<State>('restore_released', { operationId: newOperationId(), releasedIds: [id] })
              .then(state => { setState(state); setDone(`${displayName(p)} is back in the Atlas Bank.`); setReload(r => r + 1); }).catch(e => setDone(String(e))); }}>Restore to the Bank</button>
            : p.place && <button className="quiet danger" disabled={p.notes?.protected} title={p.notes?.protected ? 'Turn off protection to release it.' : undefined} onClick={() => setReleasing(true)}>Release…</button>}
        </div>
        {done && <p role="status" className="muted">{done}</p>}
      </div>
      <dl className="origin">
        <dt>OT</dt><dd>{p.originalTrainer || 'Unknown'}</dd>
        {p.originGame && <><dt>Origin game</dt><dd>{p.originGame}</dd></>}
        {p.originMark && <><dt>Origin mark</dt><dd><OriginMark mark={p.originMark} /></dd></>}
        {met.length > 0 && <><dt>Met</dt><dd>{met.join(' · ')}</dd></>}
        <dt>Now</dt><dd>{p.where}</dd>
      </dl>
    </section>

    {releasing && p.place && p.place.kind !== 'released' && <ReleaseDialog name={displayName(p)}
      target={p.place.kind === 'bank' ? { kind: 'bank', bankId: p.place.id, place: 'the Atlas Bank' } : { kind: 'save', saveId: p.place.saveId, box: p.place.box, slot: p.place.slot, hash: p.place.hash, place: p.where }}
      onClose={() => setReleasing(false)} onDone={state => { setReleasing(false); setState(state); setDone(`${displayName(p)} was released. You can restore it from Released.`); setReload(r => r + 1); }} />}
    <Tabs label="Profile sections" tabs={TABS} value={tab} onChange={setTab} />

    {tab === 'overview' && <div className="overview three">
      <div className="panel"><h3>Details</h3><dl className="facts">
        <div><dt>Nature</dt><dd>{p.nature || '—'}</dd></div>
        <div><dt>Ability</dt><dd>{p.ability || '—'}{p.abilityEffect && <small>{p.abilityEffect}</small>}</dd></div>
        <div><dt>Held item</dt><dd className="with-icon"><ItemIcon id={p.heldItemId} name={p.item} />{p.item || 'None'}</dd></div>
        <div><dt>Poké Ball</dt><dd className="with-icon"><BallIcon id={p.ballId} name={p.ball} />{p.ball || '—'}</dd></div>
        <div><dt>Shiny</dt><dd>{p.shiny ? 'Yes' : 'No'}</dd></div>
        {p.fatefulEncounter && <div><dt>Encounter</dt><dd>Fateful encounter</dd></div>}
      </dl></div>
      <div className="panel"><h3>Stats</h3>{p.stats?.length === 6 ? <Radar stats={p.stats} /> : <p className="muted">This format doesn’t record stats.</p>}</div>
      <div className="panel"><h3>Ribbons</h3>
        <div className="ribbons small">{[...ribbons, ...marks].slice(0, 12).map(r => <span key={r.key} className="ribbon earned"><RibbonIcon id={r.id} tier={r.tier} /></span>)}</div>
        <p className="muted">{earned || marks.length ? [earned && `${earned} ribbon${earned === 1 ? '' : 's'}`, marks.length && `${marks.length} mark${marks.length === 1 ? '' : 's'}`].filter(Boolean).join(' · ') : 'No ribbons yet'}</p>
        <button className="link" onClick={() => setTab('ribbons')}>All ribbons</button>
      </div>
    </div>}

    {tab === 'stats' && <div className="overview">
      <div className="panel">{p.stats?.length === 6 ? <Radar stats={p.stats} /> : <p className="muted">This format doesn’t record stats.</p>}</div>
      <div className="panel"><table className="stats">
        <thead><tr><th scope="col">Stat</th><th scope="col">Value</th><th scope="col">IV</th><th scope="col" aria-label="IV bar" /><th scope="col">EV</th></tr></thead>
        <tbody>{STATS.map((name, i) => <tr key={name}>
          <th scope="row">{name}</th><td>{p.stats?.[i] ?? '—'}</td><td>{p.ivs[i]}</td>
          <td className="bar"><span style={{ width: `${Math.min(100, ((p.ivs[i] ?? 0) / (p.ivs.some(v => v > 15) ? 31 : 15)) * 100)}%` }} /></td>
          <td>{p.evs[i]}</td>
        </tr>)}</tbody>
      </table></div>
    </div>}

    {tab === 'moves' && <ul className="moves-list">{p.moveDetails.map(m => <li key={m.id}>
      <span className="type" style={{ background: TYPE_COLORS[m.type] ?? '#6f6f6f' }}>{m.type || '—'}</span>
      <strong>{m.name}</strong>
      <small>{[m.category, m.power ? `Power ${m.power}` : '', m.accuracy ? `Accuracy ${m.accuracy}` : '', m.pp ? `${m.pp} PP` : ''].filter(Boolean).join(' · ')}</small>
      {m.effect && <p>{m.effect}</p>}
    </li>)}</ul>}

    {tab === 'ribbons' && <>
      {owned.length === 0 && open.length === 0 ? <p className="muted">This Pokémon has no ribbons or marks, and none it could still earn are known.</p> : <>
        <h2>Ribbons <span className="muted">{earned} earned</span></h2>
        <div className="ribbons">{ribbons.map(r => tile(r, true))}{open.filter(r => !r.isMark).map(r => tile({ key: r.id, id: r.id, tier: describe(r.id).name.endsWith('Ribbons') ? 1 : undefined }, false))}</div>
        {(marks.length > 0 || open.some(r => r.isMark)) && <><h2>Marks <span className="muted">{marks.length} earned</span></h2>
          <div className="ribbons">{marks.map(r => tile(r, true))}{open.filter(r => r.isMark).map(r => tile({ key: r.id, id: r.id }, false))}</div></>}
        {chosen && <div className="ribbon-note" role="status">
          <strong>{chosen.name}</strong>{chosen.title && <span className="muted"> · Title: {chosen.title}</span>}
          {chosen.description && <p>{chosen.description}</p>}
          <p className="muted">{chosen.entry?.earned ? (chosen.entry.count && !ribbon?.tier ? `Earned ${chosen.entry.count}×` : 'Earned') : 'Not earned. Still possible in a game this Pokémon can visit.'}
            {p.affixedRibbon === ribbon?.id && ' · Shown as its title'}</p>
        </div>}
      </>}
    </>}

    {tab === 'journey' && <ol className="journey">
      {p.originGame && <li><span className="pin origin"><Sprite look={p} /></span><div>
        <strong>Where it all began</strong>
        <p className="muted">{[p.metLocation && `Met at ${p.metLocation}`, p.metLevel && `Lv. ${p.metLevel}`, p.originGame && `in ${p.originGame}`].filter(Boolean).join(' · ')}</p>
      </div>{p.metDate && <time>{p.metDate}</time>}</li>}
      {p.journey.map((step, i) => { const [icon, title] = JOURNEY[step.kind]; return <li key={`${step.at}-${i}`}>
        <span className="pin">{icon}</span>
        <div><strong>{title}</strong><p className="muted">{step.kind === 'registered' ? 'Atlas gave it a permanent identity.' : [step.saveName, step.game].filter(Boolean).join(' · ')}</p></div>
        {step.game && <Cover game={step.game} small />}
        <time dateTime={step.at}>{new Date(step.at).toLocaleDateString()}</time>
      </li>; })}
      <li className="now"><span className="pin"><PokeBall size={16} /></span><div><strong>Today</strong><p className="muted">{p.where}</p></div></li>
    </ol>}

    {tab === 'notes' && <div className="notes">
      <label>Notes<textarea rows={6} maxLength={2000} value={text} onChange={e => { setText(e.target.value); setSaved(''); }} placeholder="Where you caught it, who it’s for, what it’s been through." /></label>
      <div className="actions"><button className="primary" disabled={text === (p.notes?.notes ?? '')} onClick={() => {
        void setPokemonNotes(atlasId, { ...p.notes, notes: text }).then(n => { setProfile({ ...p, notes: n }); setSaved('Notes saved.'); }).catch(e => setSaved(String(e)));
      }}>Save Notes</button>{saved && <span role="status" className="muted">{saved}</span>}</div>
      <p className="muted">Notes stay in Atlas. They never change the Pokémon itself.</p>
    </div>}
  </>;
}
