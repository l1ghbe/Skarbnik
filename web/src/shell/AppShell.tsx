import { lazy, Suspense, type ReactNode } from 'react'
import { TooltipProvider } from '@/components/ui/tooltip'
import { DemoBanner } from '@/live/LiveIndicators'
import { usePaletteOpen, usePaletteShortcut } from './palette'
import { Sidebar } from './Sidebar'
import { Topbar } from './Topbar'

// The palette (cmdk + dialog) loads the first time it is opened, not with the first screen.
const CommandPalette = lazy(() => import('./CommandPalette').then((m) => ({ default: m.CommandPalette })))

/** Sidebar on the left; top bar, demo notice and the page on the right. */
export function AppShell({ children }: { children: ReactNode }) {
  usePaletteShortcut()
  const paletteOpen = usePaletteOpen()
  return (
    <TooltipProvider delayDuration={300}>
      <div className="flex min-h-screen">
        <Sidebar />
        <div className="relative flex min-w-0 flex-1 flex-col">
          {/* A soft glow behind the top of the page; decoration only. */}
          <div aria-hidden="true" className="pointer-events-none absolute inset-x-0 top-0 h-72 bg-[radial-gradient(60%_100%_at_50%_0%,var(--glow),transparent)]" />
          <Topbar />
          <DemoBanner />
          <main className="relative flex flex-1 flex-col px-4 py-6 lg:px-8">{children}</main>
        </div>
      </div>
      {paletteOpen ? (
        <Suspense fallback={null}>
          <CommandPalette />
        </Suspense>
      ) : null}
    </TooltipProvider>
  )
}
