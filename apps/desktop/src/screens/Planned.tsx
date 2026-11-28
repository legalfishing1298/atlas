import { BookOpen, Gift, Map as MapIcon, Ticket } from 'lucide-react';
import { PokeBall } from '../art';
import { Empty, Sprite } from '../components';
import type { State } from '../api';

/** LivingDex: what Atlas can count honestly today (species held in the Bank), without inventing completion. */
export function LivingDex({ state }: { state: State }) {
  const species = [...new Map(state.bank.entries.map(e => [e.species, e])).values()].sort((a, b) => a.species - b.species);
  return <>
    <header className="page-head"><h1 className="page-title">LivingDex</h1><span className="muted">{species.length} species in your Bank</span></header>
    <p className="muted">A full LivingDex with missing entries and regional dexes is planned. Until then, these are the species Atlas already holds.</p>
    {species.length === 0 ? <Empty art={<BookOpen size={44} />} title="Your Pokédex is waiting"><p>Every Pokémon you store adds its page.</p></Empty>
      : <div className="dex-grid">{species.map(e => <div key={e.species} className="dex-entry"><Sprite look={{ ...e, shiny: false, form: 0 }} /><small>#{String(e.species).padStart(4, '0')}</small><span>{e.speciesName}</span></div>)}</div>}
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
