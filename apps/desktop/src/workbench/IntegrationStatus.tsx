import type { Collection } from '../api';
import type { Page } from './WorkbenchNavigation';

/** Capabilities are service-reported availability, never proof of gameplay validation. */
export function IntegrationStatus({ collection, onNavigate }: {
  collection: Collection; onNavigate: (page: Page) => void;
}) {
  const { capabilities: c } = collection;
  const workflows = [
    ['Save inspection', c.saveInspection, 'Managed-copy import and boxed-record inspection.', 'Games'],
    ['Pokémon storage', c.storage, 'Managed-copy deposits, box moves, favorites and protection.', 'Boxes'],
    ['Transaction recovery', c.recovery, 'Durable deposit plans, startup reconciliation and integrity findings.', 'Settings'],
    ['External save writes', c.nativeWrites, 'Requires format evidence, recovery and safe file replacement.', 'Games'],
    ['Transfers', c.transfers, 'Withdrawals and cross-game routes require verified adapters.', 'Transfers'],
    ['Google Drive synchronization', c.cloud, 'Requires OAuth and verified single-writer coordination.', 'Settings'],
  ] as const;
  return <section className="page-content integration-status">
    <h1>Integration workbench</h1>
    <p>Exercise implemented operations against the local service. This interface is temporary.</p>
    <table><caption>Service-reported capabilities · protocol {collection.protocolVersion}</caption>
      <thead><tr><th>Workflow</th><th>Availability</th><th>Scope</th><th>Inspect</th></tr></thead>
      <tbody>{workflows.map(([name, enabled, scope, page]) => <tr key={name}>
        <th scope="row">{name}</th><td>{enabled ? 'Available' : 'Unavailable'}</td><td>{scope}</td>
        <td><button onClick={() => onNavigate(page)}>Open {page}</button></td>
      </tr>)}</tbody>
    </table>
    <h2>Gameplay validation</h2>
    <details><summary>Recent deposit transactions</summary>
      <p>Prepared plans do not transfer ownership. Aborted plans made no committed ownership change. Conflicts block further deposits and require investigation.</p>
      <table><thead><tr><th>Transaction</th><th>Status</th><th>Prepared</th></tr></thead>
        <tbody>{(collection.transactions ?? []).map(transaction => <tr key={transaction.id}>
          <td>{transaction.id}</td><td>{transaction.status}</td><td>{transaction.preparedAt}</td>
        </tr>)}</tbody></table>
    </details>
    <p>Atlas does not launch games. Binary fixture tests and successful parsing do not establish gameplay compatibility. Use authorized save copies and record the game version, route and observed result separately.</p>
    <details><summary>Game validation evidence ({collection.compatibility.length} targets)</summary>
      <div className="table-scroll"><table><thead><tr><th>Game</th><th>Read</th><th>Write</th><th>Transfer</th><th>Gameplay</th><th>Evidence / limitations</th></tr></thead>
      <tbody>{collection.compatibility.map(game => <tr key={game.id}><th scope="row">{game.name}</th>
        <td>{game.read}</td><td>{game.nativeWrite}</td><td>{game.transfer}</td><td>{game.gameplay}</td>
        <td>{game.evidence} {game.limitations}</td></tr>)}</tbody></table></div>
    </details>
  </section>;
}
