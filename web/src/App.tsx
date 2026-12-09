import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { lazy, Suspense } from 'react'
import { BrowserRouter, NavLink, Navigate, Route, Routes } from 'react-router'
import { DashboardPage } from './features/dashboard/DashboardPage'
import { Loading } from './ui/Status'

// The invoices screen carries AG Grid; it is loaded on demand, not with the first screen (SPEC §12).
const InvoicesPage = lazy(() => import('./features/invoices/InvoicesPage').then((m) => ({ default: m.InvoicesPage })))

const queryClient = new QueryClient({ defaultOptions: { queries: { staleTime: 30_000, retry: 1 } } })

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>
        <div className="shell">
          <nav className="shell__nav" aria-label="Main">
            <span className="shell__brand">Skarbnik</span>
            <NavLink to="/" end>Dashboard</NavLink>
            <NavLink to="/invoices">Receivables &amp; payables</NavLink>
          </nav>
          <main className="shell__main">
            <Suspense fallback={<Loading what="the page" />}>
              <Routes>
                <Route path="/" element={<DashboardPage />} />
                <Route path="/invoices" element={<InvoicesPage />} />
                <Route path="*" element={<Navigate to="/" replace />} />
              </Routes>
            </Suspense>
          </main>
        </div>
      </BrowserRouter>
    </QueryClientProvider>
  )
}
