import { cleanup, render, screen, waitFor } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { DataGrid } from './DataGrid'
import type { RowChange, Subscribe } from './stream'

interface Row {
  id: string
  name: string
}

afterEach(() => {
  cleanup()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('DataGrid with live changes (real AG Grid)', () => {
  it('applies a pushed row through the grid API without AG Grid errors', async () => {
    const errors = vi.spyOn(console, 'error').mockImplementation(() => undefined)
    // jsdom has no matchMedia; the grid picks its light or dark theme with it.
    vi.stubGlobal('matchMedia', () => ({ matches: false, addEventListener: () => undefined, removeEventListener: () => undefined }))
    let push: ((changes: RowChange<Row>[]) => void) | undefined
    const changes: Subscribe<RowChange<Row>[]> = (listener) => {
      push = listener
      return () => { push = undefined }
    }

    render(
      <DataGrid<Row>
        rows={[{ id: 'a', name: 'First row' }]}
        columns={[{ field: 'name' }]}
        getRowId={({ data }) => data.id}
        changes={changes}
      />,
    )
    await screen.findByText('First row')
    await waitFor(() => { expect(push).toBeDefined() })

    push?.([{ id: 'b', row: { id: 'b', name: 'Pushed row' } }])

    // A missing module (e.g. ClientSideRowModelApiModule) makes AG Grid log "error #200" and drop the transaction.
    expect(await screen.findByText('Pushed row', {}, { timeout: 2000 })).toBeDefined()
    expect(errors.mock.calls.filter((c) => String(c[0]).includes('AG Grid'))).toEqual([])
  })
})
