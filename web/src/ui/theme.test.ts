import { afterEach, describe, expect, it } from 'vitest'
import { initTheme, setTheme } from './theme'

afterEach(() => {
  setTheme('system')
})

describe('theme', () => {
  it('puts the dark class on <html> and remembers the choice', () => {
    initTheme()
    setTheme('dark')
    expect(document.documentElement.classList.contains('dark')).toBe(true)
    expect(localStorage.getItem('skarbnik.theme')).toBe('dark')

    setTheme('light')
    expect(document.documentElement.classList.contains('dark')).toBe(false)
    expect(localStorage.getItem('skarbnik.theme')).toBe('light')
  })

  it('forgets the choice when following the system, which jsdom reports as light', () => {
    setTheme('dark')
    setTheme('system')
    expect(localStorage.getItem('skarbnik.theme')).toBeNull()
    expect(document.documentElement.classList.contains('dark')).toBe(false)
  })

  it('restores a saved choice on start', () => {
    localStorage.setItem('skarbnik.theme', 'dark')
    initTheme()
    expect(document.documentElement.classList.contains('dark')).toBe(true)
  })
})
