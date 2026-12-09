import { afterEach, describe, expect, it, vi } from 'vitest'
import { fetchAllInvoices, MaxPageSize } from './queries'

afterEach(() => {
  vi.unstubAllGlobals()
})

const totals = {
  count: 1500,
  receivables: { amount: '1.00', currency: 'PLN' },
  payables: { amount: '0.00', currency: 'PLN' },
  overdueCount: 0,
  overdueReceivables: { amount: '0.00', currency: 'PLN' },
}

describe('fetchAllInvoices', () => {
  it('loads every page of the filtered set with the maximum page size', async () => {
    const urls: string[] = []
    vi.stubGlobal('fetch', vi.fn((request: Request) => {
      urls.push(request.url)
      const page = Number(new URL(request.url).searchParams.get('page'))
      const items = Array.from({ length: page === 1 ? MaxPageSize : 500 }, (_, i) => ({ id: `${String(page)}-${String(i)}` }))
      return Promise.resolve(Response.json({ items, page, pageSize: MaxPageSize, totalCount: 1500, totals }))
    }))

    const result = await fetchAllInvoices({ status: 'Open', currency: 'EUR' })

    expect(result.rows).toHaveLength(1500)
    expect(result.totals).toEqual(totals)
    expect(urls).toHaveLength(2)
    expect(urls[0]).toContain('status=Open')
    expect(urls[0]).toContain('currency=EUR')
    expect(urls[1]).toContain(`page=2&pageSize=${String(MaxPageSize)}`)
  })

  it('surfaces an API error instead of returning partial data', async () => {
    vi.stubGlobal('fetch', vi.fn(() => Promise.resolve(Response.json({ title: 'Bad request' }, { status: 400 }))))

    await expect(fetchAllInvoices({})).rejects.toMatchObject({ name: 'ApiError', status: 400 })
  })
})
