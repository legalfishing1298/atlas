import { ArrowRight, Box, Cloud, Gamepad2, History, ShieldCheck } from 'lucide-react';
import type { Collection } from '../api';
import type { Page } from './WorkbenchNavigation';

/** Capabilities are service-reported availability, never proof of gameplay validation. */
export function IntegrationStatus({ collection, onNavigate }: {
  collection: Collection; onNavigate: (page: Page) => void;
}) {
  const { capabilities: c } = collection;
  const saves = collection.saves ?? [];
  const storedCount = collection.storedCount ?? 0;
  const recent = collection.transactions?.slice(0, 3) ?? [];
  return <section className="page-content home-page">
    <div className="home-hero">
      <img src="/atlas-logo.png" alt="" />
      <div><h1>Welcome to Atlas</h1><p>Play. Collect. Transfer. Anywhere.</p></div>
      <button className="primary" onClick={() => onNavigate('Games')}><Gamepad2 size={16}/> Open games</button>
    </div>
    <div className="home-metrics">
      <button onClick={() => onNavigate('Games')}><Gamepad2/><strong>{saves.length}</strong><span>Playthroughs</span></button>
      <button onClick={() => onNavigate('Boxes')}><Box/><strong>{storedCount}</strong><span>In collection</span></button>
      <button onClick={() => onNavigate('Transfers')}><ArrowRight/><strong>{c.transfers ? 'Ready' : 'Not ready'}</strong><span>Transfers</span></button>
    </div>
    <div className="home-columns">
      <section className="home-card"><div className="card-title"><div><h2>Continue playing</h2><p>Your managed save copies.</p></div><button className="text-button" onClick={() => onNavigate('Games')}>All games <ArrowRight size={14}/></button></div>
        {saves.length ? <div className="continue-list">{saves.slice(0,3).map(save => <button key={save.id} onClick={() => onNavigate('Games')}><Gamepad2 size={18}/><span><strong>{save.name}</strong><small>{save.boxed} boxed · {save.trainer || 'Trainer unavailable'}</small></span><ArrowRight size={15}/></button>)}</div> : <div className="dashboard-empty"><Gamepad2 size={30}/><p>Import a save to start your first playthrough.</p><button className="text-button" onClick={() => onNavigate('Games')}>Import a save <ArrowRight size={14}/></button></div>}</section>
      <section className="home-card"><div className="card-title"><div><h2>Collection activity</h2><p>Recent local operations.</p></div><History size={18}/></div>
        {recent.length ? <div className="activity-list">{recent.map(item => <div key={item.id}><ShieldCheck size={16}/><span><strong>{item.operation} {item.status}</strong><small>{new Date(item.preparedAt).toLocaleString()}</small></span></div>)}</div> : <div className="dashboard-empty"><Box size={30}/><p>Stored Pokémon and deposit activity appear here.</p></div>}</section>
    </div>
    <section className="sr-only" aria-label="Capability details">
      {[["Save inspection", c.saveInspection, 'Games'], ["Pokémon storage", c.storage, 'Boxes'], ["Transaction recovery", c.recovery, 'Settings'], ["External save writes", c.nativeWrites, 'Games'], ["Transfers", c.transfers, 'Transfers'], ["Google Drive synchronization", c.cloud, 'Settings']].map(([name, enabled, page]) => <div key={String(name)}><span>{String(name)}</span> <span>{enabled ? 'Available' : 'Unavailable'}</span> <button onClick={() => onNavigate(page as Page)}>Open {String(page)}</button></div>)}
      {collection.compatibility.map(game => <span key={game.id}>{game.gameplay}</span>)}
    </section>
    <section className="service-strip"><Cloud size={20}/><div><strong>Local collection</strong><p>Stored on this device. Cloud sync remains disabled while its ownership protocol is under verification.</p></div><button className="text-button" onClick={() => onNavigate('Settings')}>Settings <ArrowRight size={14}/></button></section>
  </section>;
}
