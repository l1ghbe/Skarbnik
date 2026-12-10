import { describe, expect, it } from 'vitest'
import { amountChange, compareAmounts, formatChange, formatLimitValue, formatAmount, formatDate, formatMoney, formatRunway } from './format'

const nbsp = ' '

describe('formatAmount', () => {
  it.each([
    ['0.00', '0,00'],
    ['5.10', '5,10'],
    ['999.99', '999,99'],
    ['1000.00', `1${nbsp}000,00`],
    ['10443.82', `10${nbsp}443,82`],
    ['-1134.27', `-1${nbsp}134,27`],
    ['-0.05', '-0,05'],
    ['-0.00', '0,00'],
    // Beyond Number.MAX_SAFE_INTEGER: still exact because we never convert to a number.
    ['92233720368547758.07', `92${nbsp}233${nbsp}720${nbsp}368${nbsp}547${nbsp}758,07`],
  ])('%s → %s', (input, expected) => {
    expect(formatAmount(input)).toBe(expected)
  })

  it('shows unexpected input unchanged instead of guessing', () => {
    expect(formatAmount('12.5')).toBe('12.5')
  })
})

describe('formatMoney', () => {
  it('always shows the currency', () => {
    expect(formatMoney({ amount: '10443.82', currency: 'PLN' })).toBe(`10${nbsp}443,82${nbsp}PLN`)
    expect(formatMoney({ amount: '150.00', currency: 'EUR' })).toBe(`150,00${nbsp}EUR`)
  })
})

describe('compareAmounts', () => {
  it('orders decimal strings numerically', () => {
    const sorted = ['10.00', '-2.50', '9.99', '100.00', '-10.00', '0.00', '9.10'].sort(compareAmounts)
    expect(sorted).toEqual(['-10.00', '-2.50', '0.00', '9.10', '9.99', '10.00', '100.00'])
  })
})

describe('formatDate and formatRunway', () => {
  it('formats dates in Polish order', () => {
    expect(formatDate('2026-12-09')).toBe('09.12.2026')
    expect(formatDate(null)).toBe('')
  })

  it('shows a null runway as infinity', () => {
    expect(formatRunway(null)).toBe('∞')
    expect(formatRunway('82.34')).toBe('82,34 months')
  })
})

describe('formatLimitValue', () => {
  it('shows basis points as a percentage without floating point', () => {
    expect(formatLimitValue(2500, 'BasisPoints')).toBe(`25,00${nbsp}%`)
    expect(formatLimitValue(4012, 'BasisPoints')).toBe(`40,12${nbsp}%`)
    expect(formatLimitValue(5, 'BasisPoints')).toBe(`0,05${nbsp}%`)
  })

  it('shows grosze as PLN', () => {
    expect(formatLimitValue(150_000_000, 'PlnMinor')).toBe(`1${nbsp}500${nbsp}000,00${nbsp}PLN`)
    expect(formatLimitValue(-12_345, 'PlnMinor')).toBe(`-123,45${nbsp}PLN`)
  })
})

describe('amountChange', () => {
  it('subtracts exactly on minor units and signs the result', () => {
    expect(amountChange('10443.82', '10000.00')).toBe('+443.82')
    expect(amountChange('-0.10', '0.20')).toBe('-0.30')
    expect(amountChange('0.30', '0.10')).toBe('+0.20') // 0.3 - 0.1 without floating point
    expect(amountChange('5.00', '5.00')).toBe('0.00')
    expect(amountChange('n/a', '5.00')).toBe('')
  })

  it('formats a change with its sign', () => {
    expect(formatChange('+1234.50')).toBe(`+1${nbsp}234,50`)
    expect(formatChange('-5.00')).toBe('-5,00')
  })
})
