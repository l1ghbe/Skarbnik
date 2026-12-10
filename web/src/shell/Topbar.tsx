import { Moon, Search, Sun } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Kbd } from '@/components/ui/kbd'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { LiveIndicator } from '@/live/LiveIndicators'
import { setTheme, useIsDark } from '@/ui/theme'
import { setPaletteOpen } from './palette'

const isMac = typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform)

export function Topbar() {
  const dark = useIsDark()
  return (
    <header className="sticky top-0 z-30 flex h-14 shrink-0 items-center gap-3 border-b bg-background/80 px-4 backdrop-blur-md lg:px-6">
      <button
        type="button"
        onClick={() => { setPaletteOpen(true) }}
        className="flex h-9 w-full max-w-sm cursor-pointer items-center gap-2 rounded-lg border bg-card px-3 text-sm text-muted-foreground shadow-xs transition-colors hover:bg-accent"
      >
        <Search className="size-4" aria-hidden="true" />
        <span className="flex-1 text-left">Search or jump to…</span>
        <Kbd>{isMac ? '⌘' : 'Ctrl'}</Kbd>
        <Kbd>K</Kbd>
      </button>
      <div className="ml-auto flex items-center gap-2">
        <LiveIndicator />
        <Tooltip>
          <TooltipTrigger asChild>
            <Button variant="ghost" size="icon" aria-label={dark ? 'Switch to light theme' : 'Switch to dark theme'} onClick={() => { setTheme(dark ? 'light' : 'dark') }}>
              {dark ? <Sun /> : <Moon />}
            </Button>
          </TooltipTrigger>
          <TooltipContent>{dark ? 'Light theme' : 'Dark theme'}</TooltipContent>
        </Tooltip>
      </div>
    </header>
  )
}
