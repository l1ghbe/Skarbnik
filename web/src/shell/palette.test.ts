import { describe, expect, it } from 'vitest'
import { matchCommand } from './palette'

describe('command palette matching', () => {
  it('matches the start of any word of the name or keywords', () => {
    expect(matchCommand('Dark theme', 'dark')).toBe(1)
    expect(matchCommand('Limits & alerts', 'al')).toBe(1)
    expect(matchCommand('Receivables & payables', 'overdue', ['invoices', 'overdue'])).toBe(1)
    expect(matchCommand('Scenarios', 'fx sh', ['fx', 'shock'])).toBe(1)
  })

  it('does not match letters scattered across words', () => {
    expect(matchCommand('Dashboard', 'dark', ['home', 'kpi'])).toBe(0)
    expect(matchCommand('Limits & alerts', 'its')).toBe(0)
  })
})
