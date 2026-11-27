import { Activity, Box, Gamepad2, Home, Settings, ArrowLeftRight } from "lucide-react";

export type Page = 'Integration' | 'Boxes' | 'Games' | 'LivingDex' | 'Transfers' | 'Settings';
const workspaces: { page: Page; label: string; icon: typeof Home }[] = [
  { page: 'Integration', label: 'Home', icon: Home },
  { page: 'Games', label: 'Games', icon: Gamepad2 },
  { page: 'Boxes', label: 'Collection', icon: Box },
  { page: 'Transfers', label: 'Transfers', icon: ArrowLeftRight },
  { page: 'LivingDex', label: 'Activity', icon: Activity },
  { page: 'Settings', label: 'Settings', icon: Settings },
];

/** Presentation only: navigation has no filesystem, persistence or IPC knowledge. */
export function WorkbenchNavigation({ page, onNavigate, development }: {
  page: Page; onNavigate: (page: Page) => void; development?: boolean;
}) {
  return <aside className="atlas-sidebar">
    <button className="atlas-brand" aria-label="Atlas home" onClick={() => onNavigate('Integration')}>
      <img src="/atlas-logo.png" alt="" />
      <span>Atlas</span>
    </button>
    <nav aria-label="Primary navigation">
      {workspaces.map(({ page: target, label, icon: Icon }) => <button key={target}
        aria-label={target === 'LivingDex' ? 'LivingDex' : undefined}
        aria-current={page === target ? 'page' : undefined} onClick={() => onNavigate(target)}>
        <Icon size={16} /><span>{label}</span>
      </button>)}
    </nav>
    <div className="sidebar-status">
      <span className="status-dot" />
      {development === undefined ? 'Connecting…' : development ? 'Development data' : 'Local collection'}
    </div>
  </aside>;
}
