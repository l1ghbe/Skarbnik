import { useEffect, useSyncExternalStore } from 'react'

// Open state of the command palette, shared by the ⌘K shortcut, the search button and the palette itself.
let open = false
const listeners = new Set<() => void>()

export function setPaletteOpen(next: boolean) {
  open = next
  for (const listener of listeners) listener()
}

export function usePaletteOpen(): boolean {
  return useSyncExternalStore(
    (listener) => {
      listeners.add(listener)
      return () => {
        listeners.delete(listener)
      }
    },
    () => open,
    () => false,
  )
}

/** ⌘K / Ctrl+K toggles the palette from anywhere in the signed-in app. */
export function usePaletteShortcut() {
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key.toLowerCase() === 'k' && (event.metaKey || event.ctrlKey)) {
        event.preventDefault()
        setPaletteOpen(!open)
      }
    }
    window.addEventListener('keydown', onKey)
    return () => {
      window.removeEventListener('keydown', onKey)
    }
  }, [])
}

/**
 * Every typed word must start a word of the command or its keywords. cmdk's default fuzzy match is too loose for a
 * short list: "dark" matched "Dashboard" (d-a-r in the name, k in its keyword "kpi") and ranked it first.
 */
export function matchCommand(value: string, search: string, keywords: string[] = []): number {
  const words = [value, ...keywords].join(' ').toLowerCase().split(/[\s&/,-]+/).filter(Boolean)
  const typed = search.toLowerCase().split(/\s+/).filter(Boolean)
  return typed.every((t) => words.some((w) => w.startsWith(t))) ? 1 : 0
}
