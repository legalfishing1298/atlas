export type Page = 'Integration' | 'Boxes' | 'Games' | 'LivingDex' | 'Transfers' | 'Settings';
const workspaces: Page[] = ['Integration', 'Games', 'Boxes', 'Transfers', 'LivingDex', 'Settings'];

/** Presentation only: navigation has no filesystem, persistence or IPC knowledge. */
export function WorkbenchNavigation({ page, onNavigate, development }: {
  page: Page; onNavigate: (page: Page) => void; development?: boolean;
}) {
  return <header className="workbench-header">
    <div className="workbench-title"><strong>Atlas</strong><span>Development workbench</span>
      <small>{development === undefined ? 'Service not connected' : development ? 'Isolated development data' : 'Local collection'}</small>
    </div>
    <nav aria-label="Workspaces">{workspaces.map(name => <button key={name}
      aria-current={page === name ? 'page' : undefined} onClick={() => onNavigate(name)}>{name}</button>)}</nav>
  </header>;
}
