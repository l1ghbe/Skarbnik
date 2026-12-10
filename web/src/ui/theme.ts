import { useSyncExternalStore } from 'react'

export type ThemeChoice = 'light' | 'dark' | 'system'

const storageKey = 'skarbnik.theme'
// jsdom (unit tests) has no matchMedia: treat the OS as light there.
const media = () => (typeof window.matchMedia === 'function' ? window.matchMedia('(prefers-color-scheme: dark)') : undefined)
const listeners = new Set<() => void>()

function read(): ThemeChoice {
  try {
    const value = localStorage.getItem(storageKey)
    return value === 'light' || value === 'dark' ? value : 'system'
  } catch {
    return 'system'
  }
}

let choice: ThemeChoice = 'system'

function resolve(): boolean {
  return choice === 'dark' || (choice === 'system' && media()?.matches === true)
}

function apply() {
  document.documentElement.classList.toggle('dark', resolve())
  for (const listener of listeners) listener()
}

/** Called once before the first render, so the page never flashes in the wrong theme. */
export function initTheme() {
  choice = read()
  apply()
  media()?.addEventListener('change', () => {
    if (choice === 'system') apply()
  })
}

export function setTheme(next: ThemeChoice) {
  choice = next
  try {
    if (next === 'system') localStorage.removeItem(storageKey)
    else localStorage.setItem(storageKey, next)
  } catch {
    // Private mode: the choice lasts for this page only.
  }
  apply()
}

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

/** The user's choice: light, dark or follow the operating system. */
export function useThemeChoice(): ThemeChoice {
  return useSyncExternalStore(subscribe, () => choice, () => 'system' as const)
}

/** Whether the dark theme is showing now. */
export function useIsDark(): boolean {
  return useSyncExternalStore(subscribe, resolve, () => false)
}
