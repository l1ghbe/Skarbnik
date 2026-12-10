import type { Money } from '../api/types'

// SPEC §5.3: money arrives as a decimal string ("12345.67") and the frontend only formats it.
// Formatting works on the string itself — no Number conversion, so no precision loss and no maths.

const amountPattern = /^(-?)(\d+)\.(\d{2})$/
const groupSeparator = ' ' // non-breaking space, Polish style: 1 234 567,89

/** "1234567.89" → "1 234 567,89". Unexpected input is shown as-is rather than guessed at. */
export function formatAmount(amount: string): string {
  const match = amountPattern.exec(amount)
  if (!match) {
    return amount
  }
  const [, sign, integer, fraction] = match
  const grouped = integer.replace(/\B(?=(\d{3})+(?!\d))/g, groupSeparator)
  const isZero = /^0+$/.test(integer) && fraction === '00'
  return `${isZero ? '' : sign}${grouped},${fraction}`
}

/** Every number shows its currency (SPEC §10): "10 443,82 PLN". */
export function formatMoney(money: Money): string {
  return `${formatAmount(money.amount)}${groupSeparator}${money.currency}`
}

/**
 * Orders two decimal strings numerically without converting them to numbers (for grid sorting).
 * Returns a negative number, zero or a positive number like any comparator.
 */
export function compareAmounts(a: string, b: string): number {
  const negA = a.startsWith('-')
  const negB = b.startsWith('-')
  if (negA !== negB) {
    return negA ? -1 : 1
  }
  const absA = negA ? a.slice(1) : a
  const absB = negB ? b.slice(1) : b
  const [intA = '', fracA = ''] = absA.split('.')
  const [intB = '', fracB = ''] = absB.split('.')
  const byMagnitude =
    intA.length !== intB.length
      ? intA.length - intB.length
      : intA.localeCompare(intB) || fracA.localeCompare(fracB)
  return negA ? -byMagnitude : byMagnitude
}

/** ISO date "2026-12-09" → "09.12.2026" (Polish order). */
export function formatDate(iso: string | null | undefined): string {
  if (!iso) {
    return ''
  }
  const [year, month, day] = iso.split('-')
  return year && month && day ? `${day}.${month}.${year}` : iso
}

/** Runway in months; null from the API means cash is growing (net inflow). */
export function formatRunway(months: string | null | undefined): string {
  return months == null ? '∞' : `${formatAmount(months)} months`
}

const warsawDateTime = new Intl.DateTimeFormat('pl-PL', {
  timeZone: 'Europe/Warsaw',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
})

/** ISO instant → "09.12.2026, 14:05" in Warsaw time (the business time zone, SPEC §5.4). */
export function formatDateTime(iso: string | null | undefined): string {
  return iso ? warsawDateTime.format(new Date(iso)) : ''
}

/** An integer count of hundredths as a decimal string: 2550 → "25.50", -5 → "-0.05" (no floating point). */
function hundredths(value: number): string {
  const sign = value < 0 ? '-' : ''
  const abs = Math.abs(Math.trunc(value))
  return `${sign}${String(Math.floor(abs / 100))}.${String(abs % 100).padStart(2, '0')}`
}

/**
 * A limit value in its rule's unit (SPEC F4): basis points as a percentage ("35,00 %"), grosze as PLN.
 * The API sends both as integers so that thresholds compare exactly.
 */
export function formatLimitValue(value: number, unit: 'BasisPoints' | 'PlnMinor'): string {
  return unit === 'BasisPoints'
    ? `${formatAmount(hundredths(value))}${groupSeparator}%`
    : formatMoney({ amount: hundredths(value), currency: 'PLN' })
}

function toMinor(amount: string): bigint | undefined {
  const match = amountPattern.exec(amount)
  if (!match) {
    return undefined
  }
  const [, sign, integer, fraction] = match
  const minor = BigInt(integer + fraction)
  return sign === '-' ? -minor : minor
}

/**
 * Difference of two API amounts as an amount string ("−523.10" → "-523.10", "+1.00" style sign added for gains):
 * exact integer maths on minor units, so a scenario's change is never a floating-point artefact.
 */
export function amountChange(after: string, before: string): string {
  const [a, b] = [toMinor(after), toMinor(before)]
  if (a === undefined || b === undefined) {
    return ''
  }
  const diff = a - b
  const abs = diff < 0n ? -diff : diff
  const text = `${(abs / 100n).toString()}.${(abs % 100n).toString().padStart(2, '0')}`
  return diff < 0n ? `-${text}` : diff > 0n ? `+${text}` : text
}

/** "+1234.50" or "-5.00" → "+1 234,50" / "-5,00"; the sign is kept so a change reads as one. */
export function formatChange(change: string): string {
  return change.startsWith('+') ? `+${formatAmount(change.slice(1))}` : formatAmount(change)
}
