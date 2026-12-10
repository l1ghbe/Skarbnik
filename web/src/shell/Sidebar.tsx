import { NavLink } from 'react-router'
import { useOpenAlertCount } from '@/api/queries'
import { cn } from '@/lib/utils'
import { Logo } from './Logo'
import { navItems } from './nav'
import { UserMenu } from './UserMenu'

/** Main navigation. Full labels from 1024 px; icons only below, so the content keeps its width. */
export function Sidebar() {
  const openAlerts = useOpenAlertCount()
  return (
    <aside className="sticky top-0 flex h-screen w-16 shrink-0 flex-col border-r border-sidebar-border bg-sidebar lg:w-60">
      <div className="flex h-14 items-center gap-2.5 px-4">
        <Logo className="size-7" />
        <span className="hidden text-[15px] font-semibold tracking-tight lg:inline">Skarbnik</span>
      </div>
      <nav aria-label="Main" className="flex flex-1 flex-col gap-0.5 px-2.5 py-3">
        {navItems.map((item) => {
          const alerts = item.to === '/limits' ? openAlerts : 0
          return (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.to === '/'}
              title={item.label}
              className={({ isActive }) =>
                cn(
                  'group relative flex h-9 items-center gap-3 rounded-lg px-2.5 text-sm font-medium text-muted-foreground transition-colors hover:bg-sidebar-accent hover:text-foreground',
                  isActive && 'bg-sidebar-accent text-foreground shadow-xs',
                )
              }
            >
              {({ isActive }) => (
                <>
                  <span
                    aria-hidden="true"
                    className={cn('absolute top-2 bottom-2 -left-2.5 w-0.5 rounded-full bg-primary transition-opacity', isActive ? 'opacity-100' : 'opacity-0')}
                  />
                  <item.icon className={cn('size-[18px] shrink-0', isActive && 'text-primary')} aria-hidden="true" />
                  <span className="hidden truncate lg:inline">{item.label}</span>
                  {alerts > 0 ? (
                    <span
                      aria-label={`${String(alerts)} open alerts`}
                      className="absolute top-1 right-1 flex h-4 min-w-4 items-center justify-center rounded-full bg-destructive px-1 text-[10px] font-semibold text-white tabular-nums lg:static lg:ml-auto lg:h-5 lg:min-w-5 lg:text-[11px]"
                    >
                      {alerts}
                    </span>
                  ) : null}
                </>
              )}
            </NavLink>
          )
        })}
      </nav>
      <div className="border-t border-sidebar-border p-2.5">
        <UserMenu />
      </div>
    </aside>
  )
}
