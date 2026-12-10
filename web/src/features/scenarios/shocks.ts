/** FX shock inputs as the user types them (percent), and their conversion to the API's relative shocks. */
export const currencies = ['EUR', 'USD'] as const
export type ShockInputs = Record<(typeof currencies)[number], string>

export const presets: { label: string; inputs: ShockInputs }[] = [
  { label: 'EUR −5%', inputs: { EUR: '-5', USD: '' } },
  { label: 'USD +3%', inputs: { EUR: '', USD: '3' } },
  { label: 'EUR −5%, USD +3%', inputs: { EUR: '-5', USD: '3' } },
]

/** "-5" (percent) → -0.05; whole hundredths of a percent only, so the API's 4-decimal limit always holds. */
export function toShocks(inputs: ShockInputs): Record<string, number> {
  const shocks: Record<string, number> = {}
  for (const currency of currencies) {
    const text = inputs[currency].trim().replace(',', '.').replace('−', '-')
    if (text !== '') {
      const percent = Number(text)
      if (Number.isFinite(percent) && percent !== 0) {
        shocks[currency] = Math.round(percent * 100) / 10_000
      }
    }
  }
  return shocks
}

/** Where the slider thumb sits for a typed value: the number clamped to the slider's ±20%, or 0 if unreadable. */
export function sliderValue(text: string): number {
  const percent = Number(text.trim().replace(',', '.').replace('−', '-'))
  return Number.isFinite(percent) ? Math.min(20, Math.max(-20, percent)) : 0
}
