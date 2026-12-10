import { LogOut, Monitor, Moon, Sun } from 'lucide-react'
import { useNavigate } from 'react-router'
import { Command, CommandEmpty, CommandGroup, CommandInput, CommandItem, CommandList } from '@/components/ui/command'
import { Dialog, DialogContent, DialogDescription, DialogTitle } from '@/components/ui/dialog'
import { useLogout } from '@/features/auth/auth'
import { setTheme } from '@/ui/theme'
import { navItems } from './nav'
import { matchCommand, setPaletteOpen, usePaletteOpen } from './palette'

/** Opened with ⌘K / Ctrl+K (see palette.ts): jump to a screen, switch the theme or sign out without the mouse. */
export function CommandPalette() {
  const open = usePaletteOpen()
  const navigate = useNavigate()
  const logout = useLogout()

  const run = (action: () => void) => {
    setPaletteOpen(false)
    action()
  }

  return (
    <Dialog open={open} onOpenChange={setPaletteOpen}>
      <DialogContent className="overflow-hidden p-0">
        <DialogTitle className="sr-only">Command palette</DialogTitle>
        <DialogDescription className="sr-only">Go to a screen or run a command.</DialogDescription>
        <Command loop filter={matchCommand}>
          <CommandInput placeholder="Go to a screen or run a command…" />
          <CommandList>
            <CommandEmpty>Nothing found.</CommandEmpty>
            <CommandGroup heading="Go to">
              {navItems.map((item) => (
                <CommandItem key={item.to} value={item.label} keywords={item.keywords} onSelect={() => { run(() => void navigate(item.to)) }}>
                  <item.icon />
                  {item.label}
                </CommandItem>
              ))}
            </CommandGroup>
            <CommandGroup heading="Theme">
              <CommandItem value="Light theme" onSelect={() => { run(() => { setTheme('light') }) }}><Sun />Light theme</CommandItem>
              <CommandItem value="Dark theme" onSelect={() => { run(() => { setTheme('dark') }) }}><Moon />Dark theme</CommandItem>
              <CommandItem value="System theme" onSelect={() => { run(() => { setTheme('system') }) }}><Monitor />Follow the system theme</CommandItem>
            </CommandGroup>
            <CommandGroup heading="Account">
              <CommandItem value="Sign out" onSelect={() => { run(() => { logout.mutate() }) }}><LogOut />Sign out</CommandItem>
            </CommandGroup>
          </CommandList>
        </Command>
      </DialogContent>
    </Dialog>
  )
}
