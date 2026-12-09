import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen } from '@testing-library/react'
import type { ReactNode } from 'react'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { WriteButton } from '../../ui/WriteButton'
import { RequireAuth } from './RequireAuth'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

function renderWith(ui: ReactNode, me: object | null) {
  vi.stubGlobal('fetch', vi.fn(() =>
    Promise.resolve(me === null ? new Response(null, { status: 401 }) : Response.json(me)),
  ))
  return render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={['/invoices']}>
        <Routes>
          <Route path="/login" element={<p>login page</p>} />
          <Route path="*" element={ui} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

const viewer = { id: '1', email: 'demo@skarbnik.local', displayName: 'Demo visitor', role: 'Viewer', canWrite: false, isDemo: true }
const analyst = { ...viewer, role: 'Analyst', canWrite: true, isDemo: false }

describe('RequireAuth', () => {
  it('sends a visitor without a session to the login page', async () => {
    renderWith(<RequireAuth><p>secret</p></RequireAuth>, null)

    expect(await screen.findByText('login page')).toBeDefined()
    expect(screen.queryByText('secret')).toBeNull()
  })

  it('shows the page to a signed-in user', async () => {
    renderWith(<RequireAuth><p>secret</p></RequireAuth>, viewer)

    expect(await screen.findByText('secret')).toBeDefined()
  })
})

describe('WriteButton', () => {
  it('is disabled for the demo viewer and says why', async () => {
    renderWith(<WriteButton>Acknowledge</WriteButton>, viewer)

    const button = await screen.findByRole('button', { name: 'Acknowledge' })
    await vi.waitFor(() => {
      expect(button.getAttribute('title')).toBe('Demo accounts are read-only.')
    })
    expect((button as HTMLButtonElement).disabled).toBe(true)
  })

  it('is enabled for a role that may write', async () => {
    renderWith(<WriteButton>Acknowledge</WriteButton>, analyst)

    const button = await screen.findByRole('button', { name: 'Acknowledge' })
    await vi.waitFor(() => {
      expect((button as HTMLButtonElement).disabled).toBe(false)
    })
  })
})
