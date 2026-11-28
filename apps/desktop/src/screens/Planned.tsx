import { Award, Gift, Map as MapIcon, Ticket } from 'lucide-react';
import { useState } from 'react';
import { PokeBall } from '../art';
import { Sprite } from '../components';
import { dexNumber } from '../games';
import type { BankEntry, State } from '../api';

const REGIONS = [['Kanto', 1, 151], ['Johto', 152, 251], ['Hoenn', 252, 386], ['Sinnoh', 387, 493], ['Unova', 494, 649],
  ['Kalos', 650, 721], ['Alola', 722, 809], ['Galar', 810, 905], ['Paldea', 906, 1025]] as const;
type Region = typeof REGIONS[number][0];

/**
 * LivingDex of the Atlas Bank: one of every species, by region. Owned means a Pokémon of that species is in the Bank now,
 * nothing more; missing entries are faded and Atlas does not guess how to get them.
 */
export function LivingDex({ state }: { state: State }) {
  const [region, setRegion] = useState<Region>('Kanto');
  const [chosen, setChosen] = useState<number>();
  const held = new Map<number, BankEntry[]>();
  for (const e of state.bank.entries) held.set(e.species, [...(held.get(e.species) ?? []), e]);
  const [, first, last] = REGIONS.find(r => r[0] === region)!;
  const numbers = Array.from({ length: last - first + 1 }, (_, i) => first + i);
  const have = numbers.filter(n => held.has(n)).length;
  const total = [...held.keys()].filter(n => n >= 1 && n <= 1025).length;
  const pick = chosen && held.get(chosen);
  return <>
    <header className="page-head"><h1 className="page-title">LivingDex</h1>
      <span className="muted">{total} of 1,025 species in your Bank</span></header>
    <div className="chips" role="group" aria-label="Region">{REGIONS.map(([name, a, b]) => {
      const n = Array.from({ length: b - a + 1 }, (_, i) => a + i).filter(x => held.has(x)).length;
      return <button key={name} aria-pressed={region === name} onClick={() => { setRegion(name); setChosen(undefined); }}>{name} <i>{n}/{b - a + 1}</i></button>;
    })}</div>
    <div className="dex-progress">
      <span className="track"><span style={{ width: `${(have / numbers.length) * 100}%` }} /></span>
      <strong>{have} / {numbers.length}</strong>
      {have === numbers.length && <span className="complete"><Award size={16} /> {region} complete</span>}
    </div>
    {chosen && <p className="dex-note" role="status">{pick
      ? <><strong>{dexNumber(chosen)} {pick[0]!.speciesName}</strong> · {pick.length} in your Bank, from {[...new Set(pick.map(e => e.sourceName))].join(', ')}</>
      : <><strong>{dexNumber(chosen)}</strong> · Not in your Bank yet.</>}</p>}
    <div className="dex-grid" key={region}>{numbers.map(n => {
      const entry = held.get(n)?.[0];
      return <button key={n} className={entry ? 'dex-entry owned' : 'dex-entry'} aria-pressed={chosen === n}
        aria-label={entry ? `${dexNumber(n)} ${entry.speciesName}, in your Bank` : `${dexNumber(n)}, missing`} onClick={() => setChosen(n)}>
        <Sprite box look={{ species: n, form: 0, shiny: false, gender: 0, speciesName: '' }} />
        <small>{dexNumber(n)}</small>{entry && <span>{entry.speciesName}</span>}
      </button>;
    })}</div>
  </>;
}

/** The Event Center is a planned preservation feature; nothing here activates anything. */
export function Events() {
  return <>
    <h1 className="page-title">Event Center</h1>
    <section className="event-hero">
      <div><h2>Historical events</h2><p>Restoring access to once-distributed events through normal play is planned. Nothing can be activated yet.</p></div>
      <span className="gift"><Gift size={56} /></span>
    </section>
    <ul className="event-kinds">
      <li><Gift /><strong>Mystery Gifts</strong><small>Official distributions</small></li>
      <li><Ticket /><strong>Event tickets</strong><small>Islands and special places</small></li>
      <li><MapIcon /><strong>Game events</strong><small>Encounters through normal play</small></li>
      <li><PokeBall size={24} /><strong>Event history</strong><small>Every activation, recorded</small></li>
    </ul>
    <p className="muted">Each will check the game, region and revision first, back up your save and ask before changing anything.</p>
  </>;
}
